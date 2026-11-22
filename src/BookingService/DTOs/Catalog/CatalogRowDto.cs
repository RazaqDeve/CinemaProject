using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BookingService.DTOs.Catalog
{
    public class CatalogRowDto
    {
        public Guid? Id { get; set; }

        public Guid HallId { get; set; }

        public int RowNumber { get; set; }
    }
}