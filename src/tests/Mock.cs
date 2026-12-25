// Empty test fixture with version metadata. Never installed or shipped.
using System.Reflection;
[assembly:AssemblyCompany("CSP Russian tests for CELSYS files")]
[assembly:AssemblyProduct("CLIP STUDIO PAINT")]
[assembly:AssemblyTitle("Test fixture only")]
#if V521
[assembly:AssemblyFileVersion("5.2.1.0")]
#elif SYNTHETIC
[assembly:AssemblyFileVersion("5.3.7.0")]
#elif V515
[assembly:AssemblyFileVersion("5.1.5.0")]
#elif V512
[assembly:AssemblyFileVersion("5.1.2.0")]
#elif PATCH
[assembly:AssemblyFileVersion("5.0.1.0")]
#elif V52
[assembly:AssemblyFileVersion("5.2.0.0")]
#elif V60
[assembly:AssemblyFileVersion("6.0.0.0")]
#elif V51
[assembly:AssemblyFileVersion("5.1.0.0")]
#else
[assembly:AssemblyFileVersion("5.0.0.0")]
#endif
internal static class Fixture { static void Main(){} }