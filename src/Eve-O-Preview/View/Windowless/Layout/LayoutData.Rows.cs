using System.Collections.Generic;
using Newtonsoft.Json;

namespace EveOPreview.View.Windowless.Layout
{
	/// <summary>A part of a variant's row: its name in every row of the list (RowTemplate.PartName), the states it draws, its text's key or kind.</summary>
	public sealed class RowVariantPart
	{
		[JsonProperty("part")]
		public string Part { get; set; }

		[JsonProperty("states")]
		public List<string> States { get; set; } = new List<string>();

		/// <summary>Its text's key, "sample" or "composed"; null for a part with no text.</summary>
		[JsonProperty("text")]
		public string Text { get; set; }

		/// <summary>Where the rows the variant stands for carry other fixed keys in this part: every one, in drawn order.</summary>
		[JsonProperty("keys")]
		public List<string> Keys { get; set; }
	}

	/// <summary>One part of a list's union row (T3): its name and the variants that draw it (indexes into the list's RowVariants).</summary>
	public sealed class RowPart
	{
		[JsonProperty("part")]
		public string Part { get; set; }

		[JsonProperty("in")]
		public List<int> In { get; set; } = new List<int>();
	}

	/// <summary>
	/// One value in a slot row's slot: the slot's number, the value as the mock-up draws it, and its key (null for sample data, which stays as
	/// written); or a value composed of parts (Parts)
	/// </summary>
	public sealed class TextSlot
	{
		[JsonProperty("slot")]
		public int Slot { get; set; }

		[JsonProperty("src")]
		public string Source { get; set; }

		[JsonProperty("key")]
		public string Key { get; set; }

		/// <summary>
		/// A value that is itself composed (the tools' 2026-12-08T22:45Z shape; 06's "Unticked: {0}." whose {0} is a list of keyed rows, and
		/// "Could not read {0} settings: {1}" whose {1} is a list of "{0} (line {1})" rows ending in "+ {0} more"): its parts as a composed
		/// text's (TextData.Parts), each a keyed row with its own slots or a sample, and a list's separator parts (ListText.SeparatorKey).
		/// Such a slot has no key of its own: its value in a language is its parts' (SlotFill.Parts)
		/// </summary>
		[JsonProperty("parts")]
		public List<TextPart> Parts { get; set; } = new List<TextPart>();

		/// <summary>The parts are a list: the separator parts between its items are each language's list separator (as TextData.List).</summary>
		[JsonProperty("list")]
		public bool List { get; set; }

		/// <summary>
		/// The slot holds names (a value the page sets as written, user data, that is no count): its drawn sample is no whole number. a: a text drawn
		/// with an ellipsis that holds names is cut at them and never wraps
		/// </summary>
		public bool HoldsNames => this.Parts.Count == 0 && this.Key == null && !long.TryParse(this.Source, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out _);
	}
}
