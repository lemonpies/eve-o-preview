using System.Collections.Generic;
using System.Linq;

namespace EveOPreview.View.Windowless.Layout
{
	/// <summary>
	/// A record's own copy in memory (ViewStates.Copy): every member the record file holds ([JsonProperty]), each array, list and dictionary
	/// copied too, so nothing of the copy is shared with the record. What LayoutData.Parse works out after reading is never copied: the links
	/// up (ElementData.Parent: a view's copy is linked again, an element's copy stays unlinked, as its caller links it), a collapsed table's
	/// cell borders, an element's records across views and a view's page. The same copy the record file's JSON gives, without writing and
	/// reading it (a layout copied its view and every table row its template through JSON: 1256 C1)
	/// </summary>
	internal static class RecordCopy
	{
		internal static ViewData Of(ViewData view)
		{
			return view == null ? null : new ViewData
			{
				Name = view.Name,
				Kind = view.Kind,
				SizeValues = RecordCopy.Of(view.SizeValues),
				ProbeValues = RecordCopy.Of(view.ProbeValues),
				LightTwin = view.LightTwin,
				LightOnly = view.LightOnly,
				Shows = view.Shows,
				Root = RecordCopy.Of(view.Root),
			};
		}

		internal static ElementData Of(ElementData data)
		{
			return data == null ? null : new ElementData
			{
				Name = data.Name,
				Id = data.Id,
				Entries = RecordCopy.Each(data.Entries, RecordCopy.Of),
				RowVariants = RecordCopy.Each(data.RowVariants, RecordCopy.Of),
				RowParts = RecordCopy.Each(data.RowParts, RecordCopy.Of),
				Kind = data.Kind,
				Layout = data.Layout,
				BoxValues = RecordCopy.Of(data.BoxValues),
				ProbeW = RecordCopy.Of(data.ProbeW),
				ProbeH = RecordCopy.Of(data.ProbeH),
				Style = data.Style,
				State = data.State,
				Classes = data.Classes,
				Pad = RecordCopy.Of(data.Pad),
				Border = RecordCopy.Of(data.Border),
				Margin = RecordCopy.Of(data.Margin),
				MarginAuto = RecordCopy.Of(data.MarginAuto),
				Gap = RecordCopy.Of(data.Gap),
				Radius = RecordCopy.Of(data.Radius),
				BorderSides = RecordCopy.Of(data.BorderSides),
				BorderStyle = data.BorderStyle,
				Shadow = RecordCopy.Of(data.Shadow),
				Stroke = RecordCopy.Of(data.Stroke),
				Justify = data.Justify,
				Align = data.Align,
				AlignSelf = data.AlignSelf,
				Inline = data.Inline,
				Grow = data.Grow,
				SpecW = data.SpecW,
				SpecH = data.SpecH,
				MinH = data.MinH,
				MaxW = data.MaxW,
				MaxH = data.MaxH,
				GridCols = data.GridCols,
				GridRows = data.GridRows,
				Abs = RecordCopy.Of(data.Abs),
				Collapse = data.Collapse,
				Scroll = data.Scroll,
				Clip = data.Clip,
				Icon = data.Icon,
				GlyphSpacing = data.GlyphSpacing,
				Picture = data.Picture,
				Glyph = data.Glyph,
				GlyphPx = data.GlyphPx,
				IconGlyph = RecordCopy.Of(data.IconGlyph),
				GlyphBold = data.GlyphBold,
				ScrollPastCeiling = data.ScrollPastCeiling,
				Hidden = data.Hidden,
				Opacity = RecordCopy.Of(data.Opacity),
				Scrolled = data.Scrolled,
				ContentHeight = data.ContentHeight,
				Tokens = data.Tokens == null ? null : new Dictionary<string, string>(data.Tokens),
				DrawnBy = data.DrawnBy,
				Interactive = data.Interactive,
				Furniture = data.Furniture,
				Text = RecordCopy.Of(data.Text),
				RunRole = data.RunRole,
				RunUnderline = data.RunUnderline,
				RunEllipsis = data.RunEllipsis,
				Growth = data.Growth,
				Group = data.Group,
				Children = RecordCopy.Each(data.Children, RecordCopy.Of),
			};
		}

		internal static TextData Of(TextData text)
		{
			return text == null ? null : new TextData
			{
				Key = text.Key,
				Source = text.Source,
				English = text.English,
				Sample = text.Sample,
				Role = text.Role,
				LineHeight = text.LineHeight,
				Lines = RecordCopy.Each(text.Lines, RecordCopy.Of),
				MaxContent = text.MaxContent,
				Ellipsis = text.Ellipsis,
				WhiteSpace = text.WhiteSpace,
				Align = text.Align,
				Flex = text.Flex,
				Lead = text.Lead,
				Slots = RecordCopy.Each(text.Slots, RecordCopy.Of),
				Twins = RecordCopy.Each(text.Twins, RecordCopy.Of),
				Alternates = RecordCopy.Each(text.Alternates, RecordCopy.Of),
				SingularOf = RecordCopy.Of(text.SingularOf),
				Anchor = text.Anchor,
				Markers = text.Markers == null ? null : new Dictionary<int, int>(text.Markers),
				Mode = text.Mode,
				OneLine = text.OneLine,
				Runs = text.Runs == null ? null : new List<string>(text.Runs),
				Locale = text.Locale,
				Fixed = text.Fixed,
				Parts = RecordCopy.Each(text.Parts, RecordCopy.Of),
				List = text.List,
				Strike = text.Strike,
				Underline = text.Underline,
				Italic = text.Italic,
				LetterSpacing = text.LetterSpacing,
			};
		}

		private static TextPart Of(TextPart part)
		{
			return part == null ? null : new TextPart
			{
				Source = part.Source,
				Key = part.Key,
				Locale = part.Locale,
				Slots = RecordCopy.Each(part.Slots, RecordCopy.Of),
			};
		}

		private static TextSlot Of(TextSlot slot)
		{
			return slot == null ? null : new TextSlot
			{
				Slot = slot.Slot,
				Source = slot.Source,
				Key = slot.Key,
				Parts = RecordCopy.Each(slot.Parts, RecordCopy.Of),
				List = slot.List,
			};
		}

		private static TextAlternate Of(TextAlternate alternate)
		{
			return alternate == null ? null : new TextAlternate
			{
				Key = alternate.Key,
				Locale = alternate.Locale,
				When = alternate.When,
				Twins = RecordCopy.Each(alternate.Twins, RecordCopy.Of),
			};
		}

		private static EntryData Of(EntryData entry)
		{
			return entry == null ? null : new EntryData { Key = entry.Key, Source = entry.Source, Locale = entry.Locale, Value = entry.Value };
		}

		private static RowVariant Of(RowVariant variant)
		{
			return variant == null ? null : new RowVariant
			{
				Row = variant.Row,
				Base = variant.Base,
				Classes = variant.Classes == null ? null : new List<string>(variant.Classes),
				States = variant.States == null ? null : new List<string>(variant.States),
				Text = variant.Text,
				Keys = variant.Keys == null ? null : new List<string>(variant.Keys),
				Rows = variant.Rows,
				Parts = RecordCopy.Each(variant.Parts, RecordCopy.Of),
			};
		}

		private static RowVariantPart Of(RowVariantPart part)
		{
			return part == null ? null : new RowVariantPart
			{
				Part = part.Part,
				States = part.States == null ? null : new List<string>(part.States),
				Text = part.Text,
				Keys = part.Keys == null ? null : new List<string>(part.Keys),
			};
		}

		private static RowPart Of(RowPart part)
		{
			return part == null ? null : new RowPart { Part = part.Part, In = part.In == null ? null : new List<int>(part.In) };
		}

		private static BorderSides Of(BorderSides sides)
		{
			return sides == null ? null : new BorderSides { Top = RecordCopy.Of(sides.Top), Right = RecordCopy.Of(sides.Right), Bottom = RecordCopy.Of(sides.Bottom), Left = RecordCopy.Of(sides.Left) };
		}

		private static BorderSide Of(BorderSide side)
		{
			return side == null ? null : new BorderSide { Width = side.Width, Token = side.Token };
		}

		private static ShadowData Of(ShadowData shadow)
		{
			return shadow == null ? null : new ShadowData { X = shadow.X, Y = shadow.Y, Blur = shadow.Blur, Spread = shadow.Spread, Inset = shadow.Inset, Token = shadow.Token };
		}

		private static StrokeData Of(StrokeData stroke)
		{
			return stroke == null ? null : new StrokeData { Width = stroke.Width, Dash = RecordCopy.Of(stroke.Dash), Inset = stroke.Inset, Radius = stroke.Radius, Token = stroke.Token };
		}

		private static IconGlyphData Of(IconGlyphData glyph)
		{
			return glyph == null ? null : new IconGlyphData { Box = RecordCopy.Of(glyph.Box), Px = glyph.Px };
		}

		private static T[] Of<T>(T[] values)
		{
			return values == null ? null : (T[])values.Clone();
		}

		// A list of records, each copied; null stays null (as the record file's JSON gives it)
		private static List<T> Each<T>(List<T> items, System.Func<T, T> copy)
		{
			return items?.Select(copy).ToList();
		}
	}
}
