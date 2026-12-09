using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PaymentService.Entities.Entity;

namespace PaymentService.Context
{
    public class PaymentDbContext : DbContext
    {
        public PaymentDbContext(DbContextOptions<PaymentDbContext> options) : base(options) {}

     public  DbSet<Payment> payments { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Payment>(entity =>
            {
                // Amount precision
                 entity.Property(p => p.Amount).HasPrecision(18, 2);

                // Required properties
                 entity.Property(p => p.BookingId).IsRequired();
                 entity.Property(p => p.Status).IsRequired();
                 entity.Property(p => p.Provider).IsRequired().HasMaxLength(100);

                // Index for searching payments by BookingId
                 entity.HasIndex(p => p.BookingId);
            });
        }
    }
}