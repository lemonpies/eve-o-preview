using System;
using System.Drawing;
using System.Globalization;
using Newtonsoft.Json;

namespace EveOPreview.Configuration.Implementation
{
	// A status's bleed colour as the profile writes it: "R, G, B", or "A, R, G, B" when it is see-through (null, the status's own colour, is
	// not written). It also reads what the keys held before the colour tile: the choice its own, red or yellow, by number (0, 1, 2) or by name
	// ("ItsOwn", "Red", "Yellow"), as that colour (null, StatusMarkerRows.Red, StatusMarkerRows.Yellow), and a colour as "#RRGGBB" or
	// "#AARRGGBB". A value it can't read (a typo in a hand-edited profile, a number no choice had) is the status's own colour instead of
	// making the whole profile unreadable
	public sealed class StatusBleedColorConverter : JsonConverter
	{
		public override bool CanConvert(Type objectType) => objectType == typeof(Color?);

		public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
		{
			switch (reader.TokenType)
			{
				case JsonToken.Integer:
					// a number past a long's range comes as a BigInteger: no choice either
					return (reader.Value is long choice) ? StatusBleedColorConverter.OfChoice(choice) : null;
				case JsonToken.String:
					return StatusBleedColorConverter.Parse((string)reader.Value);
				default:
					// null, or a value of another type: an object or a list is read past whole
					reader.Skip();
					return null;
			}
		}

		public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
		{
			if (value is Color colour)
			{
				writer.WriteValue(StatusBleedColorConverter.Text(colour));
			}
			else
			{
				writer.WriteNull();
			}
		}

		/// <summary>A colour as the profile writes it: "R, G, B", or "A, R, G, B" when it is see-through.</summary>
		public static string Text(Color colour)
		{
			byte[] channels = (colour.A == 255) ? new[] { colour.R, colour.G, colour.B } : new[] { colour.A, colour.R, colour.G, colour.B };
			return string.Join(", ", Array.ConvertAll(channels, channel => channel.ToString(CultureInfo.InvariantCulture)));
		}

		/// <summary>A profile's text as a bleed colour, or null: the status's own colour.</summary>
		public static Color? Parse(string text)
		{
			string value = (text ?? string.Empty).Trim();
			if (string.Equals(value, "ItsOwn", StringComparison.OrdinalIgnoreCase))
			{
				return null;
			}

			if (string.Equals(value, "Red", StringComparison.OrdinalIgnoreCase))
			{
				return StatusMarkerRows.Red;
			}

			if (string.Equals(value, "Yellow", StringComparison.OrdinalIgnoreCase))
			{
				return StatusMarkerRows.Yellow;
			}

			if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long choice))
			{
				return StatusBleedColorConverter.OfChoice(choice);
			}

			if (value.StartsWith("#", StringComparison.Ordinal))
			{
				string hex = value.Substring(1);
				if ((hex.Length == 6 || hex.Length == 8) && uint.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint argb))
				{
					return Color.FromArgb(unchecked((int)((hex.Length == 6) ? (0xFF000000u | argb) : argb)));
				}

				return null;
			}

			string[] parts = value.Split(',');
			if (parts.Length != 3 && parts.Length != 4)
			{
				return null;
			}

			int[] channels = new int[parts.Length];
			for (int i = 0; i < parts.Length; i++)
			{
				if (!int.TryParse(parts[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out channels[i]) || channels[i] < 0 || channels[i] > 255)
				{
					return null;
				}
			}

			return (channels.Length == 3) ? Color.FromArgb(channels[0], channels[1], channels[2]) : Color.FromArgb(channels[0], channels[1], channels[2], channels[3]);
		}

		// The choice the keys held before: 1 red, 2 yellow; 0 (its own) and any other number the status's own colour
		private static Color? OfChoice(long choice)
		{
			return (choice == 1) ? StatusMarkerRows.Red : (choice == 2) ? StatusMarkerRows.Yellow : (Color?)null;
		}
	}
}
