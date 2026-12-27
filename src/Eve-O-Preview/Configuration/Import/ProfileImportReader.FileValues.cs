using System;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;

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

		// An opacity as EVE-APM saves it, in percent
		private static string PercentText(double opacity)
		{
			return (opacity * 100.0).ToString("0.##", CultureInfo.InvariantCulture) + "%";
		}
	}
}
