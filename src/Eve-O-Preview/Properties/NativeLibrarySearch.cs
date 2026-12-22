using System.Runtime.InteropServices;

// Every DllImport in EVE-O names a Windows system DLL (user32, kernel32, gdi32, dwmapi, shell32, ole32, winmm,
// d2d1, dwrite):
// load them from System32 only, never from the application's folder or the current directory.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
