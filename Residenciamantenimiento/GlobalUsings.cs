// ═══════════════════════════════════════════════════════════
// GLOBAL USINGS
// Se aplican automáticamente a TODOS los archivos del proyecto.
// Sirven para compensar que ImplicitUsings está en disable.
// ═══════════════════════════════════════════════════════════

global using System;
global using System.Collections.Generic;
global using System.Linq;
global using System.Threading;
global using System.Threading.Tasks;
global using System.IO;

// WPF (UI principal)
global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Threading;

// Alias para resolver ambigüedades WPF ↔ WinForms
global using Application = System.Windows.Application;
global using MessageBox = System.Windows.MessageBox;
global using MessageBoxButton = System.Windows.MessageBoxButton;
global using MessageBoxResult = System.Windows.MessageBoxResult;
global using MessageBoxImage = System.Windows.MessageBoxImage;
global using Window = System.Windows.Window;
global using WindowState = System.Windows.WindowState;
global using UserControl = System.Windows.Controls.UserControl;
global using Button = System.Windows.Controls.Button;

// Alias WinForms (para el TrayIcon)
global using NotifyIcon = System.Windows.Forms.NotifyIcon;
global using ContextMenuStrip = System.Windows.Forms.ContextMenuStrip;
global using ToolStripMenuItem = System.Windows.Forms.ToolStripMenuItem;
global using ToolStripSeparator = System.Windows.Forms.ToolStripSeparator;