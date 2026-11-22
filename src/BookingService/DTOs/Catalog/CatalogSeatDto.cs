using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BookingService.DTOs.Catalog
{
    public class CatalogSeatDto
    {
        public Guid? Id { get; set; }

        public Guid RowId { get; set; }

        public int SeatNumber { get; set; }
    }
}