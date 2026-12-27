using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

namespace EveOPreview.Configuration.Import
{
	// How the report writes a value of the file that is an object or a list: as text, never as the JSON it is saved in
	public static partial class ProfileImportReader
	{
		// A client's saved place as the other readers write it ("x, y, width, height"), the places by name of one layout and any other object as
		// "name: value; name: value", a list as its values
		private static string TextOf(JToken token)
		{
			if (token is JObject container)
			{
				JToken[] place = new[] { nameof(ClientLayout.X), nameof(ClientLayout.Y), nameof(ClientLayout.Width), nameof(ClientLayout.Height) }
					.Select(name => container.GetValue(name, StringComparison.OrdinalIgnoreCase)).ToArray();
				return place.All(value => value is JValue)
					? string.Join(", ", place.Select(TextOf))
					: string.Join("; ", container.Properties().Select(property => $"{property.Name}: {TextOf(property.Value)}"));
			}

			return token is JArray list ? string.Join(", ", list.Select(TextOf)) : token?.ToString();
		}

		// Whether a setting saved as an object holds a value for each client, under the client's name. Any other object is one value whose names are
		// its own parts, as a component's place has X and Y
		private static bool IsPerClientList(string key)
		{
			JsonProperty property = Contract.Properties.GetClosestMatchProperty(key);
			return property == null || typeof(IDictionary).IsAssignableFrom(property.PropertyType);
		}

		// A component's place, its two shares as they are saved
		internal static string TextOf(PartPlace place)
		{
			return string.Create(CultureInfo.InvariantCulture, $"{place.X}, {place.Y}");
		}

		// The other programs by name, each with its entries' names in brackets: "notepad (Fits, Notes), pyfa". A program whose one entry has the
		// program's own name goes by that name alone
		private static string TextOf(IEnumerable<OtherProgramConfiguration> programs)
		{
			return string.Join(", ", programs.Where(program => !string.IsNullOrWhiteSpace(program?.Executable)).Select(program =>
			{
				string[] entries = program.Entries.Select(entry => entry.Name).Where(name => !string.IsNullOrWhiteSpace(name)).ToArray();
				bool nameAlone = entries.All(name => string.Equals(name, program.Executable, StringComparison.OrdinalIgnoreCase));
				return nameAlone ? program.Executable : $"{program.Executable} ({string.Join(", ", entries)})";
			}));
		}

		// An opacity as EVE-APM saves it, in percent
		private static string PercentText(double opacity)
		{
			return (opacity * 100.0).ToString("0.##", CultureInfo.InvariantCulture) + "%";
		}
	}
}
