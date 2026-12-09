using IdentityService.DTOs;
using IdentityService.Models;
using IdentityService.Service;
using IdentityService.Service.Jwt;
using IdentityService.Service.OtpRedis.SmsOtp;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;


namespace IdentityService.Controllers;

[Route("api/[controller]")]
[ApiController]
public class OtpController : ControllerBase
{
    private readonly IOtpService _otpService;
    private readonly ISmsSender _smsSender;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<OtpController> _logger;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IJwtTokenService _jwtTokenService;

    public OtpController(
        IOtpService otpService,
        ISmsSender smsSender,
        IWebHostEnvironment environment,
        ILogger<OtpController> logger,
        UserManager<ApplicationUser> userManager,
        IJwtTokenService jwtTokenService
    )
    {
        _otpService = otpService;
        _environment = environment;
        _smsSender = smsSender;
        _logger = logger;
        _userManager = userManager;
        _jwtTokenService = jwtTokenService;
    }

    [HttpPost("request")]
    [EnableRateLimiting("otp-request-by-ip")]
    public async Task<IActionResult> RequestOtp(RequestOtpRequest request, CancellationToken token)
    {
        // 1. Generate OTP
        string code = await _otpService.GenerateOtpAsync(token);

        // 2. Save OTP in Redis
        OtpSaveStatus result = await _otpService.SaveOtpAsync(request.PhoneNumber, code, token);

        switch (result)
        {
            case OtpSaveStatus.Saved:

                // 3. Send OTP through SMS.ir
                try
                {
                    await _smsSender.SendOtpAsync(request.PhoneNumber, code, token);
                }
                catch (HttpRequestException ex)
                {
                    _logger.LogError(
                        ex,
                        "MeliPayamak SMS sending failed. StatusCode: {StatusCode}",
                        ex.StatusCode
                    );

                    return StatusCode(
                        StatusCodes.Status502BadGateway,
                        new { message = "Unable to send SMS. Please try again later." }
                    );
                }

                // 4. Development response
                if (_environment.IsDevelopment())
                {
                    return Ok(
                        new
                        {
                            message = "OTP generated successfully.",
                            phoneNumber = request.PhoneNumber,
                            code = code,
                        }
                    );
                }

                // 5. Production response
                return Accepted(new { message = "OTP request accepted." });

            case OtpSaveStatus.CooldownActive:

                return StatusCode(
                    StatusCodes.Status429TooManyRequests,
                    new { message = "Please wait before requesting another OTP." }
                );

            case OtpSaveStatus.RequestLimitReached:

                return StatusCode(
                    StatusCodes.Status429TooManyRequests,
                    new { message = "You have reached the OTP request limit." }
                );

            default:

                return StatusCode(StatusCodes.Status500InternalServerError);
        }
    }

    [HttpPost("verify")]
    [EnableRateLimiting("otp-verify-by-ip")]
    public async Task<IActionResult> VerifyOtp(VerifyOtpRequest request, CancellationToken token)
    {
        var result = await _otpService.VerifyOtpAsync(request.PhoneNumber, request.Code, token);

        switch (result)
        {
            case OtpVerificationStatus.Verified:

                var phoneNumber = request.PhoneNumber.Trim();

                // Find user by phone number
                var user = await _userManager.Users.SingleOrDefaultAsync(
                    u => u.PhoneNumber == phoneNumber,
                    token
                );

                if (user == null)
                {
                    return Unauthorized(new { message = "Account not found." });
                }

                // Mark phone number as verified
                if (!user.PhoneNumberConfirmed)
                {
                    user.PhoneNumberConfirmed = true;

                    var updateResult = await _userManager.UpdateAsync(user);

                    if (!updateResult.Succeeded)
                    {
                        _logger.LogError(
                            "Failed to confirm phone number for user {UserId}",
                            user.Id
                        );

                        return StatusCode(
                            500,
                            new { message = "Could not update user verification status." }
                        );
                    }
                }

                // Generate JWT
                var tokenResponse = await _jwtTokenService.CreateAccessTokenAsync(user);

                return Ok(new { message = "OTP verified successfully.", token = tokenResponse });

            case OtpVerificationStatus.InvalidCode:

                return BadRequest(new { message = "Invalid OTP code." });

            case OtpVerificationStatus.ExpiredOrNotFound:

                return BadRequest(new { message = "OTP has expired or does not exist." });

            case OtpVerificationStatus.AttemptsExceeded:

                return StatusCode(
                    429,
                    new { message = "Maximum OTP verification attempts exceeded." }
                );

            default:

                return StatusCode(500);
        }
    }
}
