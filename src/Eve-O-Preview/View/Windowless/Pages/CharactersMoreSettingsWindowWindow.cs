using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using EveOPreview.Configuration.Implementation;
using EveOPreview.UI.Hotkeys;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The 03 More settings window's own rules (the hand half of page_code_gen.py's CharactersMoreSettingsWindowWindow, README 9.15): the title
	/// "More settings — {0}" and its badge (M1), the sub-bar's name and hint (M2), the five sections closed as the window opens (M3) with their
	/// header values (M4), Preview Mode (M5, M6), Custom Preview Settings (M7, M8), CPU Affinity (M9), Saved Preview Positions (M10), Custom Marker
	/// Settings (M11), the footer (M12) and an application window's greyed sections (M14). Every control is found by the words a view draws for
	/// it (its section's title row, its own label row), so each drawn view binds what it draws and the whole body (FullView) binds everything.
	/// The window keeps no setting: the host gives it the row's values (Show) and hands its edits on
	/// </summary>
	internal sealed partial class CharactersMoreSettingsWindowWindow
	{
		/// <summary>The five sections' title rows: Preview Mode, Custom Preview Settings, CPU Affinity, Saved Preview Positions, Custom Marker Settings.</summary>
		internal static readonly string[] SectionRows = { "48c482a6b1", "4d7506f419", "47bfa5db6f", "f2d420ca02", "0bbf100b02" };

		/// <summary>The Status markers table's name rows, in its order (CharacterMoreSettings.StatusFeatures).</summary>
		internal static readonly string[] StatusRows =
		{
			"771e05f27b", "8d9a24985e", "b6e617b212", "8c90653a4e", "f543bf507a", "37236c5d2a", "aa475bd2db", "43089e2985", "2bffb3b67c", "f040e709aa",
			"1709e7228d", "184b9c0287", "65864c803b", "d7760e123b", "99d82d1075", "31c2c85cef", "553e29a5fd", "94e315662b",
		};

		/// <summary>
		/// Overlay labels &amp; highlight's ticks (Character name, System name, Wormhole class, Custom label, Highlight active client), then the two
		/// above the Status markers table (Status markers, DPS meter), in the drawn order
		/// </summary>
		internal static readonly string[] MarkerTickRows = { "c0a090d1b6", "cc5da38f01", "f076710cda", "18d58f779f", "7b2890ceab", "f1dc927c9e", "5fc2d242da" };

		internal const int PreviewModeSection = 0;
		internal const int CustomSection = 1;
		internal const int CoresSection = 2;
		internal const int PlacesSection = 3;
		internal const int MarkersSection = 4;

		// The title, the sub-bar's hint (M2) and the header values (M4)
		private const string TitleRow = "3661eecd27";
		private const string LabelRow = "4b2caf7c3d";
		private const string HotkeyRow = "7a6dc852bc";
		private const string NotRunningRow = "74ca5f4a4e";
		private const string NotRunningNextLoginRow = "d11e07594e";
		private const string ClickHeaderRow = "9b51d2eeeb";
		private const string HintSeparator = " · ";
		private const string GlobalRow = "5f1184f7df";
		private const string OverwriteRow = "0625c54e03";
		private const string NoneRow = "6eef664840";
		private const string OverridesRow = "904c61ac94";
		private const string OneOverrideRow = "8e0a4249fa";
		private const string AllCoresValueRow = "3edfbf2c28";
		private const string CoresValueRow = "b13f65daa3";
		private const string SavedRow = "4b6c8f568a";
		private const string FollowsPreviewsRow = "8f8cc16463";
		private const string HiddenRow = "7dd8971de4";
		private const string ClientsOnlyRow = "faf05e4607";

		// Preview Mode's rows
		private static readonly string[] ChoiceRows = { "bec819b39a", "9f642d2c6e", "546ba235d8" };
		private const string ColourRow = "58337cb527";
		private const string FileRow = "5266132aab";
		private const string ChooseRow = "c3b69e661e";
		private const string ClearRow = "719ea396ad";

		// Custom Preview Settings' rows
		private const string SizeRow = "b7152342a2";
		private const string OpacityRow = "f0fa69f38b";
		private const string ZoomRow = "b7ac1c49db";
		// Direction's nine rows in ViewZoomAnchor's order (NW, N, NE, W, C, E, SW, S, SE): "Direction: Top left" to "Direction: Bottom right"
		private static readonly string[] DirectionRows =
		{
			"1fd8efcb89", "f82f0ed950", "769ecd8f70", "1bbd0e6b59", "fed8e03a98", "9503d67b23", "a8aa82eba7", "65c69fc09e", "b38cd29d2b",
		};
		private const string BorderRow = "e0d8447b28";
		private const string ResetSectionRow = "c1ad1c44bb";
		private const int ZoomLast = 15;

		// CPU Affinity's, Saved Preview Positions' and Custom Marker Settings' rows
		private const string AllCoresRow = "ff164a5195";
		private const string ApplyToAllRow = "de126e3a20";
		private const string AllowsRow = "23d5166dc1";
		private const string AllowsOneRow = "066dd92f0e";
		private const string CoreValueRow = "9a86fef01d";
		private const string ClearAllRow = "c043160a89";
		private const string ResetMarkersRow = "b193baf3eb";
		// Each saved place's "×", named for a screen reader with the place's own name
		private const string RemoveRow = "e963907dac";

		private readonly AccordionElement[] _sections = new AccordionElement[SectionRows.Length];
		private readonly HashSet<Element> _wired = new HashSet<Element>();
		private CharacterMoreSettings _shown;

		// The ratio a run of typed edits started from, and the size its last edit made. Each edit rounds to whole pixels, so taking the ratio
		// from the size again would add the errors up
		private (double Ratio, Size Size) _keptRatio;

		/// <summary>Preview Mode's radio chosen.</summary>
		internal Action<CharacterPreviewChoice> PreviewChoiceChanged { get; set; }

		/// <summary>The Colour row's swatch clicked: the host opens the colour picker.</summary>
		internal Action ImageColorClicked { get; set; }

		/// <summary>The File row's Choose… clicked: the host asks for an image file.</summary>
		internal Action ChooseFileClicked { get; set; }

		/// <summary>The File row's Clear clicked: the character's own "no image".</summary>
		internal Action ClearFileClicked { get; set; }

		/// <summary>Size ticked (the value in use as the character's own) or typed; null: unticked.</summary>
		internal Action<Size?> SizeChanged { get; set; }

		/// <summary>The size's lock clicked.</summary>
		internal Action RatioLockClicked { get; set; }

		/// <summary>Opacity in percent; null: unticked.</summary>
		internal Action<int?> OpacityChanged { get; set; }

		/// <summary>Zoom's factor and direction; both null: unticked.</summary>
		internal Action<int?, int?> ZoomChanged { get; set; }

		/// <summary>Active client border ticked (the colour in use as the character's own); null: unticked.</summary>
		internal Action<Color?> BorderColorChanged { get; set; }

		/// <summary>Active client border's swatch clicked: the host opens the colour picker.</summary>
		internal Action BorderColorClicked { get; set; }

		/// <summary>Custom Preview Settings' Reset section.</summary>
		internal Action ResetSectionClicked { get; set; }

		/// <summary>The cores the character may run on; null: All cores.</summary>
		internal Action<IReadOnlyList<bool>> CoresChanged { get; set; }

		/// <summary>Apply to all characters.</summary>
		internal Action ApplyToAllClicked { get; set; }

		/// <summary>Saved Preview Positions' Clear all.</summary>
		internal Action ClearPlacesClicked { get; set; }

		/// <summary>A saved place's "×": its index in the places shown.</summary>
		internal Action<int> RemovePlaceClicked { get; set; }

		/// <summary>(tick, ticked): one of Custom Marker Settings' ticks above its table, by its place in MarkerTickRows; ticked = hidden.</summary>
		internal Action<int, bool> MarkerTickChanged { get; set; }

		/// <summary>(status, bleed, ticked): a Status markers box; the status a StatusFeatures name, bleed its Status Bleeds column; ticked = hidden.</summary>
		internal Action<string, bool, bool> StatusChanged { get; set; }

		/// <summary>Reset to Previews defaults.</summary>
		internal Action ResetMarkersClicked { get; set; }

		/// <summary>The values shown now, or null while the view's own sample shows.</summary>
		internal CharacterMoreSettings Shown => this._shown;

		/// <summary>A section's box (0 Preview Mode to 4 Custom Marker Settings), or null where the view draws none.</summary>
		internal AccordionElement Section(int section) => this._sections[section];

		/// <summary>The window's scrolling body.</summary>
		internal ScrollBoxElement Body => this.Built.Elements.Values.OfType<ScrollBoxElement>().FirstOrDefault();

		/// <summary>The "×" of a saved place, by its index in the places shown, or null.</summary>
		internal ButtonElement PlaceRemoveButton(int place)
		{
			List<ElementData> rows = this.PlaceRows();
			return place >= 0 && place < rows.Count && this.Built.Elements.TryGetValue(rows[place].Children.Last().Key, out Element made) ? made as ButtonElement : null;
		}

		/// <summary>An approved row in the canvas's language, its slots filled and its markers gone (PreviewsPage.Row).</summary>
		internal string Row(string key, params string[] args) => ProfilesPage.PlainRow(key, this.Canvas.Language, args);

		/// <summary>Closes every section (the window opens so, M3).</summary>
		internal void CloseAllSections()
		{
			foreach (AccordionElement section in this._sections.Where(s => s != null))
			{
				section.Open = false;
			}
		}

		/// <summary>Shows a row's values (quietly: no Action is raised).</summary>
		internal void Show(CharacterMoreSettings settings)
		{
			this._shown = settings ?? throw new ArgumentNullException(nameof(settings));
			this.Quietly(() =>
			{
				this.ShowTitle(settings);
				this.ShowPreviewMode(settings);
				this.ShowCustom(settings);
				this.ShowCores(settings);
				this.ShowPlaces(settings);
				this.ShowMarkers(settings);
				this.ShowHeaders(settings);
				this._resetAllButton.Enabled = settings.Resettable;
			});
			this.ShowHint();
		}

		private partial void Bound()
		{
			foreach (ElementData data in this.View.Elements.Where(e => e.Kind == nameof(ElementKind.Accordion)))
			{
				int index = Array.FindIndex(SectionRows, row => data.Descendants().Any(d => d.Text?.Key == row));
				if (index >= 0 && this.Built.Elements.TryGetValue(data.Key, out Element made) && made is AccordionElement section)
				{
					this._sections[index] = section;
					section.OpenChanged += (sender, e) => this.ShowHint();
				}
			}

			this.WireControls();
			this.NameControls();

			// The words of a greyed line (Preview Mode's Colour and File rows, an unticked override row) in the colour 03 draws a greyed check
			// box's words in (its specimen's .cb.dis span), shown while the line is greyed
			ElementData greyedBox = CharactersPage.Data.View("specimen").Elements.First(e => e.Kind == nameof(ElementKind.CheckBox) && e.State == nameof(ElementStates.Disabled));
			string ink = greyedBox.Descendants().First(d => d.Kind == nameof(ElementKind.Label) && d.Text != null).Tokens["text"];
			Token greyed = (Token)Enum.Parse(typeof(Token), ink);
			IEnumerable<ElementData> lines = new[] { this.LineOf(PreviewModeSection, ColourRow), this.LineOf(PreviewModeSection, FileRow) }
				.Concat(new[] { SizeRow, OpacityRow, ZoomRow, BorderRow }.Select(row => this.LineOf(CustomSection, row)));
			foreach (LabelElement label in lines.SelectMany(line => this.InLine<LabelElement>(line)).Where(l => !l.DisabledInk.HasValue))
			{
				label.DisabledInk = greyed;
			}
		}

		// ------------------------------------------------------------------ finding a control by its words

		// A section's node in the view laid out now
		private ElementData SectionNode(int section)
		{
			return this._sections[section] == null ? null : this.Canvas.LayoutView.Find(this._sections[section].Name);
		}

		// The node of a section whose own words are a row's, or null
		private ElementData WordsOf(int section, string row)
		{
			return this.SectionNode(section)?.Descendants().FirstOrDefault(d => d.Text?.Key == row);
		}

		// The control of a kind made for a node or the nearest node above it, up to its section
		private T ControlAt<T>(ElementData node)
			where T : Element
		{
			for (ElementData walk = node; walk != null; walk = walk.Parent)
			{
				if (this.Built.Elements.TryGetValue(walk.Key, out Element made) && made is T found)
				{
					return found;
				}

				if (walk.Kind == nameof(ElementKind.Accordion))
				{
					break;
				}
			}

			return null;
		}

		// The control of a section whose words are a row's (a button's, a box's label)
		private T ControlOf<T>(int section, string row)
			where T : Element
		{
			ElementData words = this.WordsOf(section, row);
			return words == null ? null : this.ControlAt<T>(words);
		}

		// One of Custom Marker Settings' ticks above its table (MarkerTickRows). "Status markers" is a heading's words too, so the tick is the
		// first check box the row's words stand in
		private CheckBoxElement MarkerTick(int tick)
		{
			return this.SectionNode(MarkersSection)?.Descendants().Where(d => d.Text?.Key == MarkerTickRows[tick]).Select(this.ControlAt<CheckBoxElement>).FirstOrDefault(box => box != null);
		}

		// The line of a section a row's words stand in (the node right under the section's body)
		private ElementData LineOf(int section, string row)
		{
			ElementData walk = this.WordsOf(section, row);
			while (walk?.Parent != null && !ViewStates.Stem(walk.Parent).StartsWith("acc-body", StringComparison.Ordinal))
			{
				walk = walk.Parent;
			}

			return walk?.Parent == null ? null : walk;
		}

		// The controls of a kind in a line, in its order
		private List<T> InLine<T>(ElementData line)
			where T : Element
		{
			return line == null ? new List<T>()
				: line.Descendants().Select(d => this.Built.Elements.TryGetValue(d.Key, out Element made) ? made as T : null).Where(e => e != null).Distinct().ToList();
		}

		// The words of a line with no row of their own (a hex value, a percent): its labels without a text key, in its order
		private List<ElementData> ValuesIn(ElementData line)
		{
			return line == null ? new List<ElementData>() : line.Descendants().Where(d => d.Kind == nameof(ElementKind.Label) && d.Text != null && d.Text.Key == null).ToList();
		}

		private void SetText(ElementData node, string text)
		{
			if (node != null)
			{
				this.Canvas.SetNodeText(node.Name, text);
			}
		}

		// ------------------------------------------------------------------ the title bar, the sub-bar and the headers

		private void ShowTitle(CharacterMoreSettings settings)
		{
			ViewData view = this.Canvas.LayoutView;
			ElementData title = view.Elements.FirstOrDefault(e => e.Text?.Key == CharactersMoreSettingsWindowWindow.TitleRow);
			if (title != null)
			{
				this.Canvas.SetNodeText(title.Name, this.Row(CharactersMoreSettingsWindowWindow.TitleRow, settings.Name), settings.Name);
			}

			ElementData who = view.Elements.FirstOrDefault(e => ViewStates.Stem(e) == "ms-who");
			if (who != null)
			{
				this.Canvas.SetNodeText(who.Name, settings.Name, settings.Name);
			}
		}

		// The sub-bar's hint (M2): the label and the key joined, "Not running right now" after them while offline; an offline row with neither
		// "Not running right now · Settings apply on next login"; an online row with neither "Click any header arrow to show its settings" while
		// every section is closed, nothing once one is open
		private void ShowHint()
		{
			CharacterMoreSettings settings = this._shown;
			ElementData hint = this.Canvas.LayoutView?.Elements.FirstOrDefault(e => ViewStates.Stem(e).StartsWith("ms-hint", StringComparison.Ordinal));
			if (settings == null || hint == null)
			{
				return;
			}

			List<string> parts = new List<string>();
			if (!string.IsNullOrEmpty(settings.Label))
			{
				parts.Add(this.Row(CharactersMoreSettingsWindowWindow.LabelRow, settings.Label));
			}

			if (settings.Hotkey != System.Windows.Forms.Keys.None)
			{
				parts.Add(this.Row(CharactersMoreSettingsWindowWindow.HotkeyRow, HotkeyDisplay.Format(settings.Hotkey)));
			}

			string text;
			if (!settings.Online)
			{
				text = parts.Count > 0 ? string.Join(HintSeparator, parts.Append(this.Row(CharactersMoreSettingsWindowWindow.NotRunningRow))) : this.Row(CharactersMoreSettingsWindowWindow.NotRunningNextLoginRow);
			}
			else if (parts.Count > 0)
			{
				text = string.Join(HintSeparator, parts);
			}
			else
			{
				text = this._sections.Any(s => s != null && s.Open) ? string.Empty : this.Row(CharactersMoreSettingsWindowWindow.ClickHeaderRow);
			}

			this.Canvas.SetNodeText(hint.Name, text, settings.Label);
		}

		// Each header's value (M4), in the accent where it holds a value of the row's own; an application window's CPU Affinity and Custom
		// Marker Settings greyed with "EVE clients only" (M14)
		private void ShowHeaders(CharacterMoreSettings settings)
		{
			int overrides = settings.Overrides;
			(string Text, bool Set)[] values =
			{
				settings.PreviewChoice == CharacterPreviewChoice.FollowGlobal ? (this.Row(GlobalRow), false) : (this.Row(OverwriteRow), true),
				overrides == 0 ? (this.Row(NoneRow), false) : (this.Row(overrides == 1 ? OneOverrideRow : OverridesRow, Count(overrides)), true),
				settings.Application ? (this.Row(ClientsOnlyRow), false)
					: settings.Cores == null ? (this.Row(AllCoresValueRow, Count(settings.CoreCount), Count(settings.CoreCount)), false)
					: (this.Row(settings.CoreCount == 1 ? CoreValueRow : CoresValueRow, Count(settings.AllowedCores), Count(settings.CoreCount)), true),
				settings.Places.Count == 0 ? (this.Row(NoneRow), false) : (this.Row(SavedRow, Count(settings.Places.Count)), true),
				settings.Application ? (this.Row(ClientsOnlyRow), false)
					: settings.Hidden == 0 ? (this.Row(FollowsPreviewsRow), false) : (this.Row(HiddenRow, Count(settings.Hidden)), true),
			};

			for (int i = 0; i < this._sections.Length; i++)
			{
				AccordionElement section = this._sections[i];
				if (section == null)
				{
					continue;
				}

				section.Enabled = !(settings.Application && (i == CoresSection || i == MarkersSection));
				section.ValueSet = values[i].Set;
				ElementData value = this.SectionNode(i)?.Descendants().Skip(1).Where(d => d.Text != null).Skip(1).FirstOrDefault();
				this.SetText(value, values[i].Text);
			}
		}

		private static string Count(int value) => value.ToString(CultureInfo.CurrentCulture);

		// ------------------------------------------------------------------ Preview Mode (M5, M6)

		private void ShowPreviewMode(CharacterMoreSettings settings)
		{
			for (int i = 0; i < ChoiceRows.Length; i++)
			{
				RadioElement radio = this.ControlOf<RadioElement>(PreviewModeSection, ChoiceRows[i]);
				if (radio != null)
				{
					radio.Selected = (int)settings.PreviewChoice == i;
				}
			}

			bool image = settings.PreviewChoice == CharacterPreviewChoice.OverwriteWithImage;
			ElementData colourLine = this.LineOf(PreviewModeSection, ColourRow);
			foreach (ColorTileElement swatch in this.InLine<ColorTileElement>(colourLine))
			{
				swatch.Color = settings.ImageColor;
				swatch.Enabled = image;
			}

			this.SetText(this.ValuesIn(colourLine).FirstOrDefault(), Hex(settings.ImageColor));
			ElementData fileLine = this.LineOf(PreviewModeSection, FileRow);
			bool file = !string.IsNullOrEmpty(settings.ImageFile);
			foreach (TextFieldElement box in this.InLine<TextFieldElement>(fileLine))
			{
				if (!ReferenceEquals(this.Canvas.FocusedElement, box))
				{
					box.TextValue = System.IO.Path.GetFileName(settings.ImageFile ?? string.Empty);
				}

				box.Visible = file;
				box.Enabled = image;
			}

			foreach (ButtonElement button in this.InLine<ButtonElement>(fileLine))
			{
				button.Enabled = image;
			}

			ButtonElement clear = this.ControlOf<ButtonElement>(PreviewModeSection, ClearRow);
			if (clear != null)
			{
				clear.Visible = file;
			}

			foreach (LabelElement label in this.InLine<LabelElement>(colourLine).Concat(this.InLine<LabelElement>(fileLine)))
			{
				label.Enabled = image;
			}
		}

		private static string Hex(Color color) => ColorPickerBody.HexOf(color);

		// ------------------------------------------------------------------ Custom Preview Settings (M7, M8)

		private void ShowCustom(CharacterMoreSettings settings)
		{
			ElementData sizeLine = this.LineOf(CustomSection, SizeRow);
			Size size = settings.Size ?? settings.GlobalSize;
			List<NumberBoxElement> sides = this.InLine<NumberBoxElement>(sizeLine);
			if (sides.Count >= 2)
			{
				SetNumber(sides[0], settings.MinimumSize.Width, settings.MaximumSize.Width, size.Width);
				SetNumber(sides[1], settings.MinimumSize.Height, settings.MaximumSize.Height, size.Height);
			}

			// The ratio link between them, the line's one button: the closed chain on the accent as drawn, or the open one on a plain button, as
			// page 02 draws it (the line's icon is the "×" between the two numbers)
			ButtonElement link = this.InLine<ButtonElement>(sizeLine).FirstOrDefault();
			if (link != null)
			{
				link.Icon = settings.RatioLocked ? IconName.Lock : IconName.Unlock;
				link.Style = settings.RatioLocked ? ButtonStyle.Primary : ButtonStyle.Normal;
				link.Invalidate();
			}

			this.ShowOverrideLine(sizeLine, settings.Size.HasValue);

			ElementData opacityLine = this.LineOf(CustomSection, OpacityRow);
			int opacity = settings.Opacity ?? settings.GlobalOpacity;
			foreach (SliderElement slider in this.InLine<SliderElement>(opacityLine))
			{
				slider.Minimum = ThumbnailLimits.OpacityMin;
				slider.Maximum = ThumbnailLimits.OpacityMax;
				slider.Position = Math.Max(slider.Minimum, Math.Min(slider.Maximum, opacity));
			}

			this.SetText(this.ValuesIn(opacityLine).LastOrDefault(), this.Row(PreviewsPage.OpacityValueRow, Count(opacity)));
			this.ShowOverrideLine(opacityLine, settings.Opacity.HasValue);

			ElementData zoomLine = this.LineOf(CustomSection, ZoomRow);
			foreach (NumberBoxElement factor in this.InLine<NumberBoxElement>(zoomLine))
			{
				SetNumber(factor, PreviewsPage.ZoomFirst, ZoomLast, settings.ZoomFactor ?? settings.GlobalZoomFactor);
			}

			foreach (DropDownElement direction in this.InLine<DropDownElement>(zoomLine))
			{
				direction.SetItems(DirectionRows.Select(row => new DropDownItem(this.Row(row))));
				direction.SelectedIndex = settings.ZoomAnchor ?? settings.GlobalZoomAnchor;
			}

			this.ShowOverrideLine(zoomLine, settings.ZoomFactor.HasValue || settings.ZoomAnchor.HasValue);

			ElementData borderLine = this.LineOf(CustomSection, BorderRow);
			Color border = settings.BorderColour ?? settings.GlobalBorderColour;
			foreach (ColorTileElement swatch in this.InLine<ColorTileElement>(borderLine))
			{
				swatch.Color = border;
			}

			this.SetText(this.ValuesIn(borderLine).FirstOrDefault(), Hex(border));
			this.ShowOverrideLine(borderLine, settings.BorderColour.HasValue);
			ButtonElement reset = this.ControlOf<ButtonElement>(CustomSection, ResetSectionRow);
			if (reset != null)
			{
				reset.Enabled = settings.Overrides > 0;
			}
		}

		// An override line: its tick as the row holds an own value, its other controls greyed while unticked (M8); Reset section keeps its own rule
		private void ShowOverrideLine(ElementData line, bool own)
		{
			List<CheckBoxElement> ticks = this.InLine<CheckBoxElement>(line);
			foreach (CheckBoxElement tick in ticks)
			{
				tick.Checked = own;
			}

			HashSet<Element> inTicks = new HashSet<Element>(ticks.SelectMany(t => t.Descendants()));
			foreach (Element control in this.InLine<Element>(line).Where(e => !(e is CheckBoxElement) && !inTicks.Contains(e)))
			{
				if (control is ButtonElement button && this.ButtonRow(button) == ResetSectionRow)
				{
					continue;
				}

				control.Enabled = own;
			}
		}

		private string ButtonRow(ButtonElement button)
		{
			ElementData node = this.Canvas.LayoutView.Find(button.Name);
			return node?.Descendants().FirstOrDefault(d => d.Text?.Key != null)?.Text.Key;
		}

		private void SetNumber(NumberBoxElement box, decimal minimum, decimal maximum, decimal number)
		{
			// A number being typed stays as typed: another client's change fills the window again
			string typed = ReferenceEquals(this.Canvas.FocusedElement, box) && box.TextValue != box.Value ? box.TextValue : null;
			(int start, int length) = (box.Box.SelectionStart, box.Box.SelectionLength);
			box.Minimum = minimum;
			box.Maximum = Math.Max(minimum, maximum);
			box.Number = Math.Max(box.Minimum, Math.Min(box.Maximum, number));
			if (typed != null)
			{
				box.TextValue = typed;
				box.Box.Select(start, length);
			}
		}

		// ------------------------------------------------------------------ CPU Affinity (M9)

		private void ShowCores(CharacterMoreSettings settings)
		{
			CheckBoxElement all = this.ControlOf<CheckBoxElement>(CoresSection, AllCoresRow);
			if (all != null)
			{
				all.Checked = settings.Cores == null;
			}

			List<CheckBoxElement> cores = this.CoreBoxes();
			for (int i = 0; i < cores.Count; i++)
			{
				cores[i].Checked = settings.Cores == null || (i < settings.Cores.Count && settings.Cores[i]);
				cores[i].Enabled = settings.Cores != null && i < settings.CoreCount;
				ElementData words = this.Canvas.LayoutView.Find(cores[i].Name)?.Descendants().FirstOrDefault(d => d.Text?.Key == CoreRow);
				this.SetText(words, this.Row(CoreRow, i.ToString(CultureInfo.CurrentCulture)));
			}

			this.SetText(this.WordsOf(CoresSection, AllowsRow), this.Row(settings.CoreCount == 1 ? AllowsOneRow : AllowsRow, Count(settings.AllowedCores), Count(settings.CoreCount)));
		}

		private List<CheckBoxElement> CoreBoxes()
		{
			ElementData grid = this.SectionNode(CoresSection)?.Descendants().FirstOrDefault(d => ViewStates.Stem(d) == "core-grid");
			return grid == null ? new List<CheckBoxElement>() : this.InLine<CheckBoxElement>(grid);
		}

		// ------------------------------------------------------------------ Saved Preview Positions (M10)

		private List<ElementData> PlaceRows()
		{
			ElementData body = this.SectionNode(PlacesSection)?.Descendants().FirstOrDefault(d => ViewStates.Stem(d) == "tbody");
			return body?.Children ?? new List<ElementData>();
		}

		private void ShowPlaces(CharacterMoreSettings settings)
		{
			List<ElementData> drawn = this.PlaceRows();
			for (int i = 0; i < drawn.Count && i < settings.Places.Count; i++)
			{
				SavedPlace place = settings.Places[i];
				List<ElementData> cells = drawn[i].Children;
				ElementData name = cells.FirstOrDefault(c => c.Text != null);
				string shownName = place.ActiveClient == null ? this.Row(DefaultLayoutRow) : this.Row(ActiveClientRow, place.ActiveClient);
				this.SetText(name, shownName);
				ButtonElement remove = this.PlaceRemoveButton(i);
				if (remove != null)
				{
					remove.ScreenReaderName = this.Row(RemoveRow) + " " + shownName;
					// as Clear all: a running client's places are in use
					remove.Enabled = !settings.Online;
				}

				ElementData at = cells.Where(c => c.Text != null).Skip(1).FirstOrDefault();
				this.SetText(at, place.Position.X.ToString(CultureInfo.CurrentCulture) + ", " + place.Position.Y.ToString(CultureInfo.CurrentCulture));
			}

			ButtonElement clear = this.ControlOf<ButtonElement>(PlacesSection, ClearAllRow);
			if (clear != null)
			{
				// a running client's places are in use: they are cleared once it is offline
				clear.Enabled = settings.Places.Count > 0 && !settings.Online;
			}
		}

		// ------------------------------------------------------------------ Custom Marker Settings (M11)

		private void ShowMarkers(CharacterMoreSettings settings)
		{
			bool[] ticks =
			{
				settings.HideName, settings.HideSystemName, settings.HideWormholeClass, settings.HideLabel, settings.HideHighlight, settings.HideStatusMarkers, settings.HideDamageMeter,
			};
			for (int i = 0; i < MarkerTickRows.Length; i++)
			{
				CheckBoxElement tick = this.MarkerTick(i);
				if (tick != null)
				{
					tick.Checked = ticks[i];
				}
			}

			// With every status marker hidden the table's boxes are overridden: greyed, each keeping its own tick
			for (int i = 0; i < StatusRows.Length; i++)
			{
				List<CheckBoxElement> boxes = this.StatusBoxes(i);
				string status = CharacterMoreSettings.StatusFeatures[i];
				if (boxes.Count >= 2)
				{
					boxes[0].Checked = settings.RefusedSymbols.Contains(status, StringComparer.OrdinalIgnoreCase);
					boxes[1].Checked = status != CharacterMoreSettings.NoBleedStatus && settings.RefusedBleeds.Contains(status, StringComparer.OrdinalIgnoreCase);
					boxes[0].Enabled = !settings.HideStatusMarkers;
					boxes[1].Enabled = !settings.HideStatusMarkers && status != CharacterMoreSettings.NoBleedStatus;
				}
			}

			ButtonElement reset = this.ControlOf<ButtonElement>(MarkersSection, ResetMarkersRow);
			if (reset != null)
			{
				reset.Enabled = settings.Hidden > 0;
			}
		}

		// A status's two boxes (Status Symbols, Status Bleeds), in its table row
		private List<CheckBoxElement> StatusBoxes(int status)
		{
			ElementData words = this.WordsOf(MarkersSection, StatusRows[status]);
			return words?.Parent == null ? new List<CheckBoxElement>() : this.InLine<CheckBoxElement>(words.Parent);
		}

		// ------------------------------------------------------------------ the controls' acts

		// Every control the view draws, wired once
		private void WireControls()
		{
			for (int i = 0; i < ChoiceRows.Length; i++)
			{
				CharacterPreviewChoice choice = (CharacterPreviewChoice)i;
				RadioElement radio = this.ControlOf<RadioElement>(PreviewModeSection, ChoiceRows[i]);
				this.Wire(radio, () => radio.SelectedChanged += (sender, e) =>
				{
					if (radio.Selected)
					{
						this.Raise(() => this.PreviewChoiceChanged?.Invoke(choice));
					}
				});
			}

			foreach (ColorTileElement swatch in this.InLine<ColorTileElement>(this.LineOf(PreviewModeSection, ColourRow)))
			{
				this.Wire(swatch, () => swatch.Clicked += (sender, e) => this.Raise(() => this.ImageColorClicked?.Invoke()));
			}

			this.WireClick(PreviewModeSection, ChooseRow, () => this.ChooseFileClicked?.Invoke());
			this.LockFileBox();
			this.WireClick(PreviewModeSection, ClearRow, () => this.ClearFileClicked?.Invoke());
			this.WireCustom();
			this.WireCores();
			this.WireClick(PlacesSection, ClearAllRow, () => this.ClearPlacesClicked?.Invoke());
			this.WirePlaces();
			this.WireMarkers();
		}

		// The saved places' "×", with the hover of a table's remove button, not the title bar close's
		private void WirePlaces()
		{
			int count = this.PlaceRows().Count;
			for (int i = 0; i < count; i++)
			{
				int place = i;
				ButtonElement remove = this.PlaceRemoveButton(place);
				if (remove != null)
				{
					remove.LookVariant = nameof(ButtonStyle.Bare);
					// a running client's "×" looks as inactive as it is
					remove.DisabledInk = Token.DisabledText;
				}

				this.Wire(remove, () => remove.Clicked += (sender, e) => this.Raise(() => this.RemovePlaceClicked?.Invoke(place)));
			}
		}

		// A typed width or height: with the lock on, the other side follows at the ratio the run of edits started from, as the Previews page's
		// boxes keep it (MainForm.BoxEdited); off, the sides as typed
		private Size SidesTyped(Size typed, bool width)
		{
			CharacterMoreSettings shown = this._shown;
			Size was = shown == null ? Size.Empty : shown.Size ?? shown.GlobalSize;
			if (shown == null || !shown.RatioLocked || was.Width <= 0 || was.Height <= 0)
			{
				this._keptRatio = default;
				return typed;
			}

			double ratio = this._keptRatio.Ratio > 0 && this._keptRatio.Size == was ? this._keptRatio.Ratio : (double)was.Width / was.Height;
			Size kept = width ? new Size(typed.Width, PreviewShapes.HeightFor(ratio, typed.Width)) : new Size((int)Math.Round(typed.Height * ratio), typed.Height);
			Size size = PreviewShapes.ClampKeepingRatio(kept, ratio, shown.MinimumSize, shown.MaximumSize);
			this._keptRatio = (ratio, size);
			return size;
		}

		private void WireCustom()
		{
			ElementData sizeLine = this.LineOf(CustomSection, SizeRow);
			List<NumberBoxElement> sides = this.InLine<NumberBoxElement>(sizeLine);
			this.WireTick(sizeLine, on => this.SizeChanged?.Invoke(on ? this._shown?.Size ?? this._shown?.GlobalSize : null));
			for (int i = 0; i < sides.Count && i < 2; i++)
			{
				NumberBoxElement side = sides[i];
				bool width = i == 0;
				this.Wire(side, () => side.NumberChanged += (sender, e) => this.Raise(() =>
				{
					if (sides.Count >= 2)
					{
						this.SizeChanged?.Invoke(this.SidesTyped(new Size((int)sides[0].Number, (int)sides[1].Number), width));
					}
				}));
			}

			foreach (ButtonElement lockButton in this.InLine<ButtonElement>(sizeLine))
			{
				this.Wire(lockButton, () => lockButton.Clicked += (sender, e) => this.Raise(() =>
				{
					this._keptRatio = default;
					this.RatioLockClicked?.Invoke();
				}));
			}

			ElementData opacityLine = this.LineOf(CustomSection, OpacityRow);
			this.WireTick(opacityLine, on => this.OpacityChanged?.Invoke(on ? this._shown?.Opacity ?? this._shown?.GlobalOpacity : null));
			foreach (SliderElement slider in this.InLine<SliderElement>(opacityLine))
			{
				this.Wire(slider, () => slider.PositionChanged += (sender, e) =>
				{
					this.SetText(this.ValuesIn(opacityLine).LastOrDefault(), this.Row(PreviewsPage.OpacityValueRow, Count(slider.Position)));
					this.Raise(() => this.OpacityChanged?.Invoke(slider.Position));
				});
			}

			ElementData zoomLine = this.LineOf(CustomSection, ZoomRow);
			NumberBoxElement factor = this.InLine<NumberBoxElement>(zoomLine).FirstOrDefault();
			DropDownElement direction = this.InLine<DropDownElement>(zoomLine).FirstOrDefault();
			this.WireTick(zoomLine, on => this.ZoomChanged?.Invoke(
				on ? this._shown?.ZoomFactor ?? this._shown?.GlobalZoomFactor : null,
				on ? this._shown?.ZoomAnchor ?? this._shown?.GlobalZoomAnchor : null));
			if (factor != null && direction != null)
			{
				this.Wire(factor, () => factor.NumberChanged += (sender, e) => this.Raise(() => this.ZoomChanged?.Invoke((int)factor.Number, Math.Max(0, direction.SelectedIndex))));
				this.Wire(direction, () => direction.SelectionChanged += (sender, e) => this.Raise(() => this.ZoomChanged?.Invoke((int)factor.Number, Math.Max(0, direction.SelectedIndex))));
			}

			ElementData borderLine = this.LineOf(CustomSection, BorderRow);
			this.WireTick(borderLine, on => this.BorderColorChanged?.Invoke(on ? this._shown?.BorderColour ?? this._shown?.GlobalBorderColour : null));
			foreach (ColorTileElement swatch in this.InLine<ColorTileElement>(borderLine))
			{
				this.Wire(swatch, () => swatch.Clicked += (sender, e) => this.Raise(() => this.BorderColorClicked?.Invoke()));
			}

			this.WireClick(CustomSection, ResetSectionRow, () => this.ResetSectionClicked?.Invoke());
		}

		private void WireCores()
		{
			CheckBoxElement all = this.ControlOf<CheckBoxElement>(CoresSection, AllCoresRow);
			this.Wire(all, () => all.CheckedChanged += (sender, e) => this.Raise(() =>
			{
				int count = this._shown?.CoreCount ?? this.CoreBoxes().Count;
				this.CoresChanged?.Invoke(all.Checked ? null : Enumerable.Repeat(true, count).ToList());
			}));
			List<CheckBoxElement> cores = this.CoreBoxes();
			foreach (CheckBoxElement core in cores)
			{
				this.Wire(core, () => core.CheckedChanged += (sender, e) => this.Raise(() =>
				{
					int count = this._shown?.CoreCount ?? cores.Count;
					this.CoresChanged?.Invoke(cores.Take(count).Select(c => c.Checked).ToList());
				}));
			}

			this.WireClick(CoresSection, ApplyToAllRow, () => this.ApplyToAllClicked?.Invoke());
		}

		private void WireMarkers()
		{
			for (int i = 0; i < MarkerTickRows.Length; i++)
			{
				int which = i;
				CheckBoxElement tick = this.MarkerTick(i);
				this.Wire(tick, () => tick.CheckedChanged += (sender, e) => this.Raise(() => this.MarkerTickChanged?.Invoke(which, tick.Checked)));
			}

			for (int i = 0; i < StatusRows.Length; i++)
			{
				string status = CharacterMoreSettings.StatusFeatures[i];
				List<CheckBoxElement> boxes = this.StatusBoxes(i);
				for (int column = 0; column < boxes.Count && column < 2; column++)
				{
					bool bleed = column == 1;
					CheckBoxElement box = boxes[column];
					this.Wire(box, () => box.CheckedChanged += (sender, e) => this.Raise(() => this.StatusChanged?.Invoke(status, bleed, box.Checked)));
				}
			}

			this.WireClick(MarkersSection, ResetMarkersRow, () => this.ResetMarkersClicked?.Invoke());
		}

		// The File row's box only shows the file's name, never the path to store (M6): Choose… and Clear change the file
		private void LockFileBox()
		{
			foreach (TextFieldElement box in this.InLine<TextFieldElement>(this.LineOf(PreviewModeSection, FileRow)))
			{
				box.ReadOnly = true;
			}
		}

		// An override line's tick: ticked hands the value in use on as the row's own, unticked hands null on
		private void WireTick(ElementData line, Action<bool> act)
		{
			CheckBoxElement tick = this.InLine<CheckBoxElement>(line).FirstOrDefault();
			this.Wire(tick, () => tick.CheckedChanged += (sender, e) => this.Raise(() => act(tick.Checked)));
		}

		private void WireClick(int section, string row, Action act)
		{
			ButtonElement button = this.ControlOf<ButtonElement>(section, row);
			this.Wire(button, () => button.Clicked += (sender, e) => this.Raise(act));
		}

		private void Wire(Element control, Action wire)
		{
			if (control != null && this._wired.Add(control))
			{
				wire();
			}
		}
	}
}
