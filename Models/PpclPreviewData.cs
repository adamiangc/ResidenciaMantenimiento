using System;
using System.Collections.Generic;

namespace ResidenciaMantenimiento.Models
{
    public class PpclPreviewData
    {
        public string Titulo { get; set; } = "Vista previa PPCL";
        public string Subtitulo { get; set; } = "";
        public string Mes { get; set; } = "";
        public string Operario { get; set; } = "";
        public string Firma { get; set; } = "";
        public string FechaTexto { get; set; } = "";
        public string Origen { get; set; } = "";

        public List<string> Avisos { get; set; } = new();
        public List<string> AvisosCriticos { get; set; } = new();
        public List<PpclPreviewTabla> Tablas { get; set; } = new();

        public bool TieneCriticos => AvisosCriticos.Count > 0;
        public bool TieneAvisos => Avisos.Count > 0;
        public bool SinNada => !TieneCriticos && !TieneAvisos;
    }

    public class PpclPreviewTabla
    {
        public string Titulo { get; set; } = "";
        public List<string> Columnas { get; set; } = new();
        public List<FilaPreview> Filas { get; set; } = new();

        public int NumFilas => Filas?.Count ?? 0;
        public bool Vacia => NumFilas == 0;
        public string ContadorFilas => Vacia ? "sin datos" : $"{NumFilas} fila(s)";
    }

    /// <summary>
    /// Fila de preview con propiedades nombradas (Col0..Col19) porque WPF
    /// no siempre resuelve bindings a arrays o indexers. Garantía 100%.
    /// </summary>
    public class FilaPreview
    {
        public string Col0 { get; set; } = "";
        public string Col1 { get; set; } = "";
        public string Col2 { get; set; } = "";
        public string Col3 { get; set; } = "";
        public string Col4 { get; set; } = "";
        public string Col5 { get; set; } = "";
        public string Col6 { get; set; } = "";
        public string Col7 { get; set; } = "";
        public string Col8 { get; set; } = "";
        public string Col9 { get; set; } = "";
        public string Col10 { get; set; } = "";
        public string Col11 { get; set; } = "";
        public string Col12 { get; set; } = "";
        public string Col13 { get; set; } = "";
        public string Col14 { get; set; } = "";
        public string Col15 { get; set; } = "";
        public string Col16 { get; set; } = "";
        public string Col17 { get; set; } = "";
        public string Col18 { get; set; } = "";
        public string Col19 { get; set; } = "";

        public FilaPreview(string[] valores)
        {
            valores ??= Array.Empty<string>();

            Col0 = Get(valores, 0);
            Col1 = Get(valores, 1);
            Col2 = Get(valores, 2);
            Col3 = Get(valores, 3);
            Col4 = Get(valores, 4);
            Col5 = Get(valores, 5);
            Col6 = Get(valores, 6);
            Col7 = Get(valores, 7);
            Col8 = Get(valores, 8);
            Col9 = Get(valores, 9);
            Col10 = Get(valores, 10);
            Col11 = Get(valores, 11);
            Col12 = Get(valores, 12);
            Col13 = Get(valores, 13);
            Col14 = Get(valores, 14);
            Col15 = Get(valores, 15);
            Col16 = Get(valores, 16);
            Col17 = Get(valores, 17);
            Col18 = Get(valores, 18);
            Col19 = Get(valores, 19);
        }

        private static string Get(string[] v, int i)
            => (i >= 0 && i < v.Length) ? (v[i] ?? "") : "";
    }
}