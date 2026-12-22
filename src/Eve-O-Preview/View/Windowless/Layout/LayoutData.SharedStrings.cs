using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;

namespace EveOPreview.View.Windowless.Layout
{
	public sealed partial class LayoutData
	{
		// One per read: a record repeats the same kinds, tokens, roles and ids in every element of every view, and Newtonsoft makes a new
		// string for each. The first copy stands for all of them
		private sealed class SharedStrings : JsonConverter<string>
		{
			private readonly Dictionary<string, string> _seen = new Dictionary<string, string>(StringComparer.Ordinal);

			public override bool CanWrite => false;

			public override string ReadJson(JsonReader reader, Type objectType, string existingValue, bool hasExistingValue, JsonSerializer serializer)
			{
				if (reader.TokenType == JsonToken.Null)
				{
					return null;
				}

				if (reader.Value == null)
				{
					throw new JsonSerializationException($"a text expected at {reader.Path}, found {reader.TokenType}");
				}

				string value = Convert.ToString(reader.Value, CultureInfo.InvariantCulture);
				if (this._seen.TryGetValue(value, out string first))
				{
					return first;
				}

				this._seen.Add(value, value);
				return value;
			}

			public override void WriteJson(JsonWriter writer, string value, JsonSerializer serializer)
			{
				throw new NotSupportedException();
			}
		}
	}
}
