using System;
using System.Collections.Generic;
using System.Linq;

namespace ResidenciaMantenimiento.Services
{
    public class InformesPdfService
    {
        private readonly DatabaseService _db;

        public InformesPdfService()
        {
            _db = App.Database ?? new DatabaseService();
        }

        // ═══════════════════════════════════════════════════════
        //  Contactos
        // ═══════════════════════════════════════════════════════
        public void GenerarPdfContactos(string ruta)
        {
            var contactos = _db.GetContactos()
                .Where(c => !c.IsDeleted)
                .OrderBy(c => c.Nombre)
                .ToList();

            var cabeceras = new[] { "Nombre", "Empresa", "Teléfono", "Email", "Notas" };
            var filas = contactos.Select(c => new[]
            {
                c.Nombre ?? "",
                c.Empresa ?? "",
                c.Telefono ?? "",
                c.Email ?? "",
                c.Notas ?? ""
            }).ToList();

            ReportService.GenerarPdfEstandar(
                ruta,
                "LISTADO DE CONTACTOS",
                $"Total: {filas.Count} contacto(s)",
                cabeceras,
                filas);
        }

        // ═══════════════════════════════════════════════════════
        //  Repuestos
        // ═══════════════════════════════════════════════════════
        public void GenerarPdfRepuestos(string ruta)
        {
            var repuestos = _db.GetRepuestos()
                .Where(r => !r.IsDeleted)
                .OrderBy(r => r.Codigo)
                .ToList();

            var cabeceras = new[] { "Código", "Nombre", "Stock", "Mínimo", "Estado" };
            var filas = repuestos.Select(r => new[]
            {
                r.Codigo ?? "",
                r.Nombre ?? "",
                r.Stock.ToString(),
                r.Minimo.ToString(),
                r.Stock <= r.Minimo ? "⚠️ BAJO" : "OK"
            }).ToList();

            int bajoStock = repuestos.Count(r => r.Stock <= r.Minimo);
            string subtitulo = bajoStock > 0
                ? $"Total: {filas.Count} · {bajoStock} bajo mínimo"
                : $"Total: {filas.Count} repuesto(s)";

            ReportService.GenerarPdfEstandar(
                ruta,
                "LISTADO DE REPUESTOS",
                subtitulo,
                cabeceras,
                filas);
        }

        // ═══════════════════════════════════════════════════════
        //  Productos / Códigos
        // ═══════════════════════════════════════════════════════
        public void GenerarPdfProductos(string ruta)
        {
            var productos = _db.GetProductos()
                .Where(p => !p.IsDeleted)
                .OrderBy(p => p.Codigo)
                .ToList();

            var cabeceras = new[] { "Código", "Descripción" };
            var filas = productos.Select(p => new[]
            {
                p.Codigo ?? "",
                p.Descripcion ?? ""
            }).ToList();

            ReportService.GenerarPdfEstandar(
                ruta,
                "CATÁLOGO DE CÓDIGOS",
                $"Total: {filas.Count} código(s)",
                cabeceras,
                filas);
        }

        public void GenerarPdfControlSeguridad(string ruta)
        {
            var items = _db.GetControlSeguridad(); // solo los no borrados

            var cabeceras = new[] {
        "HAB.", "TIMBRE", "BUSCA", "PILA", "TIMBRE", "BUSCA", "PILA"
    };

            var filas = items.Select(i => new[] {
        i.Habitacion,
        i.HabTimbre, i.HabBusca, i.HabPila,
        i.AseoTimbre, i.AseoBusca, i.AseoPila
    }).ToList();

            // Nota: la cabecera agrupada (HABITACION / ASEO) no la soporta
            // directamente GenerarPdfEstandar, pero puedes añadir una fila
            // de subtítulo o adaptar el método.
            ReportService.GenerarPdfEstandar(
                ruta,
                "CONTROL DE SEGURIDAD",
                $"Total: {filas.Count} habitación(es) revisada(s)",
                cabeceras,
                filas);
        }
    }
}