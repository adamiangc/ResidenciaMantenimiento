using System;
using System.Collections.Generic;

namespace ResidenciaMantenimiento.Models
{
    public class MantenimientoExport
    {
        public string Fecha { get; set; } = string.Empty;
        public string Ubicacion { get; set; } = string.Empty;
        public string Tipo { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public string Tecnico { get; set; } = string.Empty;
        public int Urgente { get; set; }
        public string SyncId { get; set; } = Guid.NewGuid().ToString();
    }

    public class ExportContainer
    {
        public string Version { get; set; } = "1.0";
        public DateTime FechaExportacion { get; set; } = DateTime.Now;
        public string Origen { get; set; } = "Residencia Virgen de las Nieves - Escritorio";
        public List<MantenimientoExport> Mantenimientos { get; set; } = new();
        public string SyncId { get; set; } = Guid.NewGuid().ToString();
    }
}
