using System.Reflection;

// The one place for the version: the settings, the file properties of Meong.exe and the release on GitHub all follow this.
[assembly: AssemblyTitle("Meong")]
[assembly: AssemblyProduct("Meong")]
[assembly: AssemblyDescription("Pixel cats on your desktop that chat with your AI CLI")]
[assembly: AssemblyVersion(Meong.Ver.Now + ".0")]
[assembly: AssemblyFileVersion(Meong.Ver.Now + ".0")]
[assembly: AssemblyInformationalVersion(Meong.Ver.Now)]

namespace Meong
{
    static class Ver { public const string Now = "1.6.0"; }
}
