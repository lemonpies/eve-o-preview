using System;
using System.Reflection;
using System.Runtime.InteropServices;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The three Runtime values of the About page (08 D7, D8): the version, the platform and the runtime, program-built and the same in every
	/// language. The page shows them through one settable source (AboutPage.ValueSource): the running program's by default, the record's
	/// sample data in the pictures and the tests (D20)
	/// </summary>
	internal sealed class AboutValues
	{
		internal AboutValues(string version, string platform, string runtime)
		{
			this.Version = version;
			this.Platform = platform;
			this.Runtime = runtime;
		}

		/// <summary>{Major}.{Minor}.{Build}.{Revision} of the program ("8.0.2.88").</summary>
		internal string Version { get; }

		/// <summary>"Windows ({arch})", or "Linux (Wine, {arch})" in the Linux build.</summary>
		internal string Platform { get; }

		/// <summary>".NET {major} Desktop" from the running runtime.</summary>
		internal string Runtime { get; }

		/// <summary>The record's sample data (README 8.8): the values the mock-up draws.</summary>
		internal static AboutValues Sample { get; } = new AboutValues("8.0.2.88", "Windows (x64)", ".NET 10 Desktop");

		/// <summary>The running program's values: the entry assembly's version, the process architecture, the running runtime.</summary>
		internal static AboutValues Running()
		{
			Version version = (Assembly.GetEntryAssembly() ?? typeof(AboutValues).Assembly).GetName().Version ?? new Version(0, 0, 0, 0);
			string version4 = $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}";
#if LINUX
			string system = "Linux (Wine, ";
#else
			string system = "Windows (";
#endif
			return new AboutValues(version4, system + AboutValues.ArchitectureName(RuntimeInformation.ProcessArchitecture) + ")",
				".NET " + Environment.Version.Major.ToString(System.Globalization.CultureInfo.InvariantCulture) + " Desktop");
		}

		/// <summary>The architecture as the page writes it (x64, x86, Arm64): the process's, never the machine's.</summary>
		internal static string ArchitectureName(Architecture architecture)
		{
			switch (architecture)
			{
				case Architecture.X64:
					return "x64";
				case Architecture.X86:
					return "x86";
				case Architecture.Arm64:
					return "Arm64";
				default:
					return architecture.ToString();
			}
		}

		/// <summary>
		/// The text Copy version info puts on the clipboard (D17): the Runtime card's lines as drawn, "Version: ...", "Platform: ...",
		/// "Runtime: ..." (English labels, the shown values), CRLF between the lines and none after the last
		/// </summary>
		internal string CopyText()
		{
			return "Version: " + this.Version + "\r\nPlatform: " + this.Platform + "\r\nRuntime: " + this.Runtime;
		}
	}
}
