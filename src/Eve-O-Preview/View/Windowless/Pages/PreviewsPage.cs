using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless.Pages
{
	/// <summary>
	/// The 02 Previews page's Tab 1, Preview settings (the hand half of page_code_gen.py's PreviewsPage, README 9.15): the drop-downs' lists from
	/// their rows (the Shape list of the monitors and Custom, Enlarge 2x to 15x, Direction the nine places, the line style Flow, Solid and Dashed),
	/// the greyed rules (Overwrite previews' colour and file while unticked, Enlarge and
	/// Direction while Enlarge when hover over is off, each overlay component's controls while its box is unticked, the DPS meter's colours while its
	/// box is unticked: PreviewsPage.DamageMeter.cs), the Wormhole class row shown while System name is ticked (PreviewsPage.WormholeClass.cs), the
	/// screen-reader names of the
	/// boxes with no text of their own, and the values the window shows. The page keeps no setting: the window gives it the values and hands
	/// its edits on (PreviewsTabs holds this tab's canvas and Tab 2's)
	/// </summary>
	internal sealed partial class PreviewsPage
	{
		// The Shape list's rows: the main monitor, another monitor by its number, and Custom
		internal const string MainMonitorRow = "d1737de942";
		internal const string MonitorRow = "2b2f46f4cd";
		internal const string CustomShapeRow = "081ae3fdc4";

		// The coverage caption under the monitor box and the opacity value beside its slider
		internal const string CoverageRow = "bec64192ad";
		internal const string OpacityValueRow = "1200f20674";

		// The monitor box, its caption, and the previews the window draws in it in place of the three drawn ones (ShowMonitorPreviews)
		internal const string MonitorBox = "mon-box";
		internal const string CoverageCaption = "mon-cap:" + PreviewsPage.CoverageRow;
		internal const string MonitorPreviewsName = "mon-previews";

		// Zoom's rows, 2x to 15x in whole steps: the factor is the index + 2
		internal static readonly string[] ZoomRows =
		{
			"8b48f47fb2", "229e7ea146", "64f2c0d3c5", "33fe888d0a", "6a80d50e3a", "04d27eeeba", "921da7c8a1", "60355bb98c", "6606dad3ae", "9e4ff338ba",
			"857767f520", "d414e522af", "6d6e89cbcd", "4f201233a4",
		};

		/// <summary>The smallest zoom factor the Zoom list holds (its first row).</summary>
		internal const int ZoomFirst = 2;

		// The nine places in ViewZoomAnchor's order (NW, N, NE, W, C, E, SW, S, SE): Direction's rows
		internal static readonly string[] PlaceRows =
		{
			"04b38cf935", "cae0435c41", "c1cc898f94", "8ae1c34bd3", "a2391118c8", "954daa8b00", "1a7ce96fd0", "cce7f2f2f0", "c2fc57681a",
		};

		// The line style's rows, each with its style: Flow (the two comets, the default), Solid, Dashed. Not ViewOutlineStyle's order, whose
		// numbers the profiles hold
		internal static readonly (ViewOutlineStyle Style, string Row)[] LineStyles =
		{
			(ViewOutlineStyle.DualComet, "86eff8eb78"), (ViewOutlineStyle.Solid, "d00635865c"), (ViewOutlineStyle.Dash, "7b0a09ba9c"),
		};

		/// <summary>The line style's place in the list.</summary>
		internal static int LineStyleIndex(ViewOutlineStyle style) => Array.FindIndex(PreviewsPage.LineStyles, line => line.Style == style);

		// The rows that name a box with no text of its own for a screen reader: the ratio lock, a colour tile, and each overlay tile's column
		internal const string RatioLockRow = "370bda7fc6";
		internal const string ColorRow = "1d0c8304ba";
		internal const string FontColorRow = "1d269b4a87";
		internal const string EdgeColorRow = "ce2e6ecdb4";

		// The picked image (B13): the file box the greyed record's excerpt draws after a file is picked, its name and its clear button, on the
		// Overwrite row before Choose file…; hidden while no file is picked
		internal const string PickedFileRecord = "02-previews-greyed-states-and-picked-file";
		private const string PickedFileBox = "file-tb#0";
		private const string OverwriteRow = "frow#4";
		private const string FileLabel = "mut-lab:2c3cafa4db";

		// The Overwrite row's Color and File labels, greyed with the row (the greyed record's Overwrite states: .mut-lab.dis)
		private static readonly string[] OverwriteLabels = { "mut-lab:1d0c8304ba#0", PreviewsPage.FileLabel };
		private Element _pickedFile;
		private Element _pickedFileName;
		private ButtonElement _clearFileButton;
		private MonitorPreviewsElement _monitorPreviews;

		/// <summary>The previews drawn in the monitor box, or null while the window has drawn none there (the record's three show).</summary>
		internal MonitorPreviewsElement MonitorPreviews => this._monitorPreviews;

		/// <summary>
		/// Draws previews of a size on the main monitor in the monitor box, as many as asked (as fit), in place of the three the record draws
		/// (each in their look), and hides the coverage caption under the box; nothing where the view draws no monitor box (a page built alone
		/// keeps the record's drawing)
		/// </summary>
		internal void ShowMonitorPreviews(Size monitor, Size preview, int count)
		{
			if (!this.Built.Elements.TryGetValue(PreviewsPage.MonitorBox, out Element box))
			{
				return;
			}

			if (this._monitorPreviews == null)
			{
				// the drawn previews' look, and the box's 1 px border (.mon-box border 1px) the previews stand inside
				BoxElement drawn = box.Children.OfType<BoxElement>().FirstOrDefault();
				float border = box is BoxElement framed && framed.Border.HasValue ? 1f : 0f;
				this._monitorPreviews = new MonitorPreviewsElement(PreviewsPage.MonitorPreviewsName, drawn?.Fill, drawn?.Border, drawn?.Radius ?? 0f, border);
				foreach (Element child in box.Children.ToList())
				{
					child.Visible = false;
				}

				box.Add(this._monitorPreviews);
			}

			this._monitorPreviews.Set(monitor, preview, count);
			if (this.Built.Elements.TryGetValue(PreviewsPage.CoverageCaption, out Element caption))
			{
				caption.Visible = false;
			}
		}

		/// <summary>The picked file's x clicked: the window clears the picked image.</summary>
		internal Action ClearFileClicked { get; set; }

		/// <summary>An approved row in the canvas's language, its slots filled and its markers gone.</summary>
		internal string Row(string key, params string[] args) => ProfilesPage.PlainRow(key, this.Canvas.Language, args);

		/// <summary>Shows the Shape list: the monitors (the main one first, each "Like monitor n" after it, with its size) and Custom, one chosen.</summary>
		internal void SetShapes(IReadOnlyList<Size> monitors, int selected)
		{
			List<string> rows = new List<string>();
			for (int i = 0; i < monitors.Count; i++)
			{
				string width = monitors[i].Width.ToString(System.Globalization.CultureInfo.CurrentCulture);
				string height = monitors[i].Height.ToString(System.Globalization.CultureInfo.CurrentCulture);
				rows.Add(i == 0 ? this.Row(PreviewsPage.MainMonitorRow, width, height)
					: this.Row(PreviewsPage.MonitorRow, (i + 1).ToString(System.Globalization.CultureInfo.CurrentCulture), width, height));
			}

			rows.Add(this.Row(PreviewsPage.CustomShapeRow));
			this.Quietly(() =>
			{
				this._shapeDropDown.SetItems(rows.Select(r => new DropDownItem(r)));
				this._shapeDropDown.SelectedIndex = Math.Max(0, Math.Min(rows.Count - 1, selected));
			});
		}

		/// <summary>Ticks or unticks a box of the page by its id (PreviewsNames.Elements), without raising its Action; the greyed rules follow.</summary>
		internal void SetChecked(string key, bool value)
		{
			this.Quietly(() => this.Element<CheckBoxElement>(key).Checked = value);
			this.ShowWormholeRow();
			this.ShowStates();
		}

		/// <summary>Sets a slider of the page by its id: its range and its value, without raising its Action.</summary>
		internal void SetSlider(string key, int minimum, int maximum, int position)
		{
			SliderElement slider = this.Element<SliderElement>(key);
			this.Quietly(() =>
			{
				slider.Minimum = minimum;
				slider.Maximum = maximum;
				slider.Position = position;
			});
		}

		/// <summary>Sets a number box of the page by its id: its range and its value, without raising its Action.</summary>
		internal void SetNumber(string key, decimal minimum, decimal maximum, decimal number)
		{
			NumberBoxElement box = this.Element<NumberBoxElement>(key);
			this.Quietly(() =>
			{
				box.Minimum = minimum;
				box.Maximum = maximum;
				box.Number = number;
			});
		}

		/// <summary>Shows whether width and height keep their ratio: the button between them draws the closed chain, or the open one.</summary>
		internal void SetRatioLink(bool linked)
		{
			this._ratioLockButton.Icon = linked ? IconName.Lock : IconName.Unlock;
			this._ratioLockButton.Invalidate();
		}

		/// <summary>Chooses a drop-down's row by its index, without raising its Action.</summary>
		internal void SetChoice(string key, int index)
		{
			DropDownElement box = this.Element<DropDownElement>(key);
			this.Quietly(() => box.SelectedIndex = Math.Max(0, Math.Min(box.Items.Count - 1, index)));
		}

		/// <summary>Shows a colour tile's colour by its id.</summary>
		internal void SetColor(string key, Color color)
		{
			this.Element<ColorTileElement>(key).Color = color;
		}

		/// <summary>Shows a font button's font name (user data: a cut name shows whole on hover or keyboard focus).</summary>
		internal void SetFontName(string key, string name)
		{
			this.Canvas.SetNodeText(key, name ?? string.Empty);
			this.NameFontButton(this.Find<ButtonElement>(key), name);
		}

		/// <summary>An element of the page by its id, as its kind.</summary>
		internal T Element<T>(string key)
			where T : Element
		{
			return this.Find<T>(key);
		}

		/// <summary>
		/// The greyed rules: Overwrite previews' labels, colour tile, picked file and Choose… while it is unticked (B10 to B13), Zoom and Direction while Enable zoom on
		/// hover is unticked (C14), and each overlay component's controls while its box is unticked (D14), the DPS meter's among them
		/// </summary>
		internal void ShowStates()
		{
			bool overwrite = this._overwritePreviewsCheckBox.Checked;
			this._overwriteColorColorTile.Enabled = overwrite;
			this._chooseFileButton.Enabled = overwrite;
			foreach (string label in PreviewsPage.OverwriteLabels)
			{
				this.Built.Elements[label].Enabled = overwrite;
			}

			if (this._pickedFile != null)
			{
				foreach (Element part in this._pickedFile.Descendants())
				{
					part.Enabled = overwrite;
				}
			}

			bool zoom = this._zoomEnabledCheckBox.Checked;
			this._zoomFactorDropDown.Enabled = zoom;
			this._zoomDirectionDropDown.Enabled = zoom;
			foreach ((CheckBoxElement box, Element[] controls) in this.ComponentRows())
			{
				foreach (Element control in controls)
				{
					control.Enabled = box.Checked;
				}
			}
		}

		// The Overlay components card's rows: each row's box and the controls it greys
		private IEnumerable<(CheckBoxElement Box, Element[] Controls)> ComponentRows()
		{
			yield return (this._characterNameCheckBox, new Element[] { this._nameSizeSlider, this._nameFontButton, this._nameFontColorColorTile, this._nameEdgeColorColorTile, this._nameEdgeNumberBox });
			yield return (this._labelCheckBox, new Element[] { this._labelSizeSlider, this._labelFontButton, this._labelFontColorColorTile, this._labelEdgeColorColorTile, this._labelEdgeNumberBox });
			yield return (this._systemNameCheckBox, new Element[] { this._systemSizeSlider, this._systemFontButton, this._systemFontColorColorTile, this._systemEdgeColorColorTile, this._systemEdgeNumberBox });
			yield return (this._wormholeClassCheckBox, new Element[] { this._wormholeSizeSlider, this._wormholeFontButton });
			yield return (this._activeClientCheckBox, new Element[] { this._activeSizeSlider, this._activeStyleDropDown, this._activeColorColorTile });
			yield return (this._statusMarkersCheckBox, new Element[] { this._markersSizeSlider });
			yield return (this._damageMeterCheckBox, this.DamageMeterControls());
		}

		private partial void Bound()
		{
			this.Quietly(() =>
			{
				this._zoomFactorDropDown.SetItems(PreviewsPage.ZoomRows.Select(row => new DropDownItem(this.Row(row))));
				this._zoomDirectionDropDown.SetItems(PreviewsPage.PlaceRows.Select(row => new DropDownItem(this.Row(row))));
				this._activeStyleDropDown.SetItems(PreviewsPage.LineStyles.Select(line => new DropDownItem(this.Row(line.Row))));
			});

			// the boxes with no text of their own, named for a screen reader (README 6): the ratio lock, the Overwrite colour tile, and each
			// overlay tile by its row's component name and its column's
			this._ratioLockButton.ScreenReaderName = this.Row(PreviewsPage.RatioLockRow);
			this._overwriteColorColorTile.ScreenReaderName = this.Row(PreviewsPage.ColorRow);
			this.NameTiles(this._characterNameCheckBox, this._nameFontColorColorTile, this._nameEdgeColorColorTile);
			this.NameTiles(this._systemNameCheckBox, this._systemFontColorColorTile, this._systemEdgeColorColorTile);
			this.NameTiles(this._labelCheckBox, this._labelFontColorColorTile, this._labelEdgeColorColorTile);
			this._activeColorColorTile.ScreenReaderName = this._activeClientCheckBox.Text + " " + this.Row(PreviewsPage.ColorRow);
			this.NameControls();

			this.AttachPickedFile();
			this.BindDamageMeter();
			this._overwritePreviewsCheckBox.CheckedChanged += (sender, e) => this.ShowStates();
			this._zoomEnabledCheckBox.CheckedChanged += (sender, e) => this.ShowStates();
			foreach ((CheckBoxElement box, _) in this.ComponentRows())
			{
				box.CheckedChanged += (sender, e) => this.ShowStates();
			}

			this._systemNameCheckBox.CheckedChanged += (sender, e) => this.ShowWormholeRow();
			this.ShowStates();
		}

		// The picked file's box from its record (PageFromData.Attach), hidden until a file is picked; its x named for a screen reader (719ea396ad).
		// The box takes the room this page's Overwrite row leaves beyond the record's (the wizard's Step 5 draws the row wider than the Previews
		// page): its file name grows by it and the x keeps its place at the box's end, as in the record
		private void AttachPickedFile()
		{
			ElementData drawn = LayoutData.Load(PreviewsPage.PickedFileRecord).View("excerpt-1").Elements.First(e => e.Key == PreviewsPage.PickedFileBox);
			ElementData row = this.View.Elements.First(e => e.Key == PreviewsPage.OverwriteRow);
			float more = PreviewsPage.RoomIn(row, null) - PreviewsPage.RoomIn(drawn.Parent, drawn);
			ElementData donor = ViewStates.Copy(drawn);
			ElementData name = donor.Children.First(c => c.Grow > 0f);
			donor.BoxValues[2] += more;
			name.BoxValues[2] += more;
			foreach (ElementData after in donor.Children.Skip(donor.Children.IndexOf(name) + 1))
			{
				TableRows.Move(after, more, 0f);
			}

			donor.Link(null);
			this._pickedFile = PageFromData.Attach(this.Canvas, this.Built, donor, PreviewsPage.OverwriteRow, PreviewsPage.FileLabel);
			this._pickedFileName = this._pickedFile.Descendants().OfType<LabelElement>().First();
			this._clearFileButton = this._pickedFile.Descendants().OfType<ButtonElement>().First();
			this._clearFileButton.ScreenReaderName = this.Row("719ea396ad");
			this._clearFileButton.Clicked += (sender, e) => this.Raise(() => this.ClearFileClicked?.Invoke());
		}

		// A row's width less its children's, one left out (the record's row holds the picked file's box; the page's doesn't)
		private static float RoomIn(ElementData row, ElementData leftOut)
		{
			return row.Box.Width - row.Children.Where(c => c != leftOut).Sum(c => c.Box.Width);
		}

		/// <summary>Shows the picked image's file name in its box, or hides the box when none is picked (empty).</summary>
		internal void SetPickedFile(string path)
		{
			bool picked = !string.IsNullOrEmpty(path);
			if (picked)
			{
				string name = System.IO.Path.GetFileName(path);
				this.Canvas.SetNodeText(this._pickedFileName.Name, name, name);
			}

			this._pickedFile.Visible = picked;
			this.ShowStates();
		}

		// The rows for the names of the controls named by a label beside them (README 6): Enlarge, Direction, Edge thickness, Style, Font
		private const string ZoomRow = "b7ac1c49db";
		private const string DirectionRow = "fd8e45bac7";
		private const string EdgeThicknessRow = "ca1ce5aebd";
		private const string StyleRow = "99a0efc6cf";
		private const string FontRow = "b97c4d4cdd";

		// The drop-downs, sliders and number boxes, named for a screen reader by the label beside them, an overlay row's by its component and
		// its column (as NameTiles names the row's tiles); the font buttons by their component, their column and the font they show
		private void NameControls()
		{
			this._shapeDropDown.ScreenReaderName = this.Row("ea5c1a20b7");
			this._sizeSlider.ScreenReaderName = this.Row("b7152342a2");
			this._opacitySlider.ScreenReaderName = this.Row("f0fa69f38b");
			this._zoomFactorDropDown.ScreenReaderName = this.Row(PreviewsPage.ZoomRow);
			this._zoomDirectionDropDown.ScreenReaderName = this.Row(PreviewsPage.DirectionRow);
			foreach ((CheckBoxElement row, SliderElement size, NumberBoxElement edge, ButtonElement font) in new[]
			{
				(this._characterNameCheckBox, this._nameSizeSlider, this._nameEdgeNumberBox, this._nameFontButton),
				(this._systemNameCheckBox, this._systemSizeSlider, this._systemEdgeNumberBox, this._systemFontButton),
				(this._labelCheckBox, this._labelSizeSlider, this._labelEdgeNumberBox, this._labelFontButton),
			})
			{
				size.ScreenReaderName = row.Text + " " + this.Row("b7152342a2");
				edge.ScreenReaderName = row.Text + " " + this.Row(PreviewsPage.EdgeThicknessRow);
				this.NameFontButton(font, font.Text);
			}

			this.NameWormholeRow();
			this._markersSizeSlider.ScreenReaderName = this._statusMarkersCheckBox.Text + " " + this.Row("b7152342a2");
			this._activeSizeSlider.ScreenReaderName = this._activeClientCheckBox.Text + " " + this.Row("b7152342a2");
			this._activeStyleDropDown.ScreenReaderName = this._activeClientCheckBox.Text + " " + this.Row(PreviewsPage.StyleRow);
		}

		// A font button: its component (the row's box), its column and the font it shows, so the four rows' buttons are told apart
		private void NameFontButton(ButtonElement font, string family)
		{
			CheckBoxElement row = this.ComponentRows().First(r => r.Controls.Contains(font)).Box;
			font.ScreenReaderName = row.Text + " " + this.Row(PreviewsPage.FontRow) + (string.IsNullOrEmpty(family) ? string.Empty : " " + family);
		}

		// An overlay row's two colour tiles, named by the row's component and their column (as LoginScreensWindow names its boxes)
		private void NameTiles(CheckBoxElement row, ColorTileElement font, ColorTileElement edge)
		{
			font.ScreenReaderName = row.Text + " " + this.Row(PreviewsPage.FontColorRow);
			edge.ScreenReaderName = row.Text + " " + this.Row(PreviewsPage.EdgeColorRow);
		}
	}
}
