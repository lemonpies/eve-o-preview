using System.Drawing;
using System.Collections.Generic;
using EveOPreview.View.Windowless.Layout;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// A run-time dialog's parts as layout data, so DialogWindow lays its title, message and buttons out through LayoutPass and grows by the
	/// same rules as a page: the floor is the mock-up dialog's shape with the least content (DialogWindow's constants: 368 wide, the 32 px
	/// title bar, the body's 10 px padding, the 34 px footer, a primary at least 74 wide); every text is measured in the dialog's language. A
	/// button grows right into the footer's free room, the title right and then the dialog wider, the message down
	/// </summary>
	internal static class DialogLayout
	{
		private static readonly float BodyLine = EngineFonts.SizePx(FontRole.Body) * 1.15f;

		private static ElementData Node(string name, string layout, float x, float y, float w, float h)
		{
			return new ElementData { Name = name, Kind = "Box", Layout = layout, BoxValues = new[] { x, y, w, h }, ProbeW = new float[4], ProbeH = new float[4] };
		}

		private static ElementData Text(string name, string text, FontRole role, bool reflow, float lineHeight, float x, float y, float w, float h, float maxContent)
		{
			// The line stands centred in its box, as the dialog draws it
			float lineTop = y + ((h - lineHeight) / 2f);
			ElementData node = DialogLayout.Node(name, "text", x, y, w, h);
			node.Text = new TextData
			{
				Key = name,
				Source = text ?? string.Empty,
				English = text ?? string.Empty,
				Role = role.ToString(),
				LineHeight = lineHeight,
				Mode = reflow ? "reflow" : "line",
				MaxContent = maxContent,
				WhiteSpace = reflow ? "normal" : "nowrap",
				Align = "left",
				Lines = new List<float[]> { new[] { x, lineTop, x + w, lineTop + lineHeight } },
			};
			return node;
		}

		/// <summary>The dialog's view: its texts (title, message), whether it has a text box, and its buttons (name and text, accept first).</summary>
		public static ViewData View(string title, string message, bool field, IReadOnlyList<(string Name, string Text)> buttons)
		{
			return DialogLayout.View(title, message, field, buttons, DialogWindow.DialogWidth, SizeF.Empty, 0f, null);
		}

		/// <summary>
		/// A dialog of its own width with a fixed-size body of its own (the pickers, 00 sections 6 and 7: "Custom", laid out by its window)
		/// and a least width for every footer button (their "min-width: 72px"; 0: the accept's 74 and the others' padding); a small button at the
		/// footer's left splits it (.ms-foot.split: the font picker's "Reset to default", 00 4258)
		/// </summary>
		public static ViewData View(string title, string message, bool field, IReadOnlyList<(string Name, string Text)> buttons, float dialogWidth, SizeF custom, float buttonMin, (string Name, string Text)? leftButton)
		{
			const float b = DialogWindow.Border;
			float inner = dialogWidth - (2 * b);
			ElementData root = DialogLayout.Node("Dialog", "column", 0f, 0f, dialogWidth, 0f);
			root.Border = new[] { b, b, b, b };

			ElementData bar = DialogLayout.Node("TitleBar", "row", b, b, inner, DialogWindow.TitleBarHeight);
			bar.Border = new[] { 0f, 0f, b, 0f };
			bar.Align = "center";
			bar.Pad = new[] { 0f, DialogWindow.BarPadding, 0f, DialogWindow.BarPadding };
			float middle = b + ((DialogWindow.TitleBarHeight - b) / 2f);
			ElementData square = DialogLayout.Node("IconSquare", "leaf", b + DialogWindow.BarPadding, middle - (DialogWindow.IconSize / 2f), DialogWindow.IconSize, DialogWindow.IconSize);
			float closeLeft = b + inner - DialogWindow.BarPadding - DialogWindow.CloseWidth;
			float titleLeft = square.BoxValues[0] + DialogWindow.IconSize + DialogWindow.TitleGap;
			ElementData titleNode = DialogLayout.Text("Title", title, FontRole.BodyBold, false, DialogWindow.TitleBarHeight - b, titleLeft, b, closeLeft - titleLeft, DialogWindow.TitleBarHeight - b, 0f);
			ElementData close = DialogLayout.Node("Close", "leaf", closeLeft, middle - (DialogWindow.CloseHeight / 2f), DialogWindow.CloseWidth, DialogWindow.CloseHeight);
			bar.Children.AddRange(new[] { square, titleNode, close });

			float top = b + DialogWindow.TitleBarHeight;
			float lineHeight = DialogWindow.MessageLine * EngineFonts.SizePx(FontRole.Body);
			float bodyHeight = DialogWindow.BodyPadding * 2f;
			ElementData body = DialogLayout.Node("Body", "column", b, top, inner, 0f);
			body.Pad = new[] { DialogWindow.BodyPadding, DialogWindow.BodyPadding, DialogWindow.BodyPadding, DialogWindow.BodyPadding };
			body.Align = "normal";
			float y = top + DialogWindow.BodyPadding;
			float left = b + DialogWindow.BodyPadding;
			float width = inner - (2 * DialogWindow.BodyPadding);
			if (message != null)
			{
				body.Children.Add(DialogLayout.Text("Message", message, FontRole.Body, true, lineHeight, left, y, width, lineHeight, width));
				y += lineHeight;
				bodyHeight += lineHeight;
				if (field)
				{
					body.Gap = new[] { DialogWindow.BodyGap, 0f };
					y += DialogWindow.BodyGap;
					bodyHeight += DialogWindow.BodyGap;
				}
			}

			if (field)
			{
				body.Children.Add(DialogLayout.Node("Field", "leaf", left, y, width, TextFieldElement.Height));
				bodyHeight += TextFieldElement.Height;
			}

			if (!custom.IsEmpty)
			{
				body.Children.Add(DialogLayout.Node("Custom", "leaf", left, y, custom.Width, custom.Height));
				bodyHeight += custom.Height;
			}

			body.BoxValues[3] = bodyHeight;
			float footerTop = top + bodyHeight;
			ElementData footer = DialogLayout.Node("Footer", "row", b, footerTop, inner, DialogWindow.FooterHeight);
			footer.Border = new[] { b, 0f, 0f, 0f };
			footer.Pad = new[] { 0f, DialogWindow.BarPadding, 0f, 0f };
			footer.Gap = new[] { 0f, DialogWindow.ButtonGap };
			footer.Justify = "flex-end";
			footer.Align = "center";
			// The least buttons, right-aligned: the accept at its 74 px minimum, each other one its padding and border alone
			float empty = 2f * (ButtonElement.NormalPadding + ButtonElement.BorderWidth);
			float buttonTop = footerTop + b + ((DialogWindow.FooterHeight - b - ButtonElement.NormalHeight) / 2f);
			float right = b + inner - DialogWindow.BarPadding;
			List<ElementData> row = new List<ElementData>();
			for (int i = buttons.Count - 1; i >= 0; i--)
			{
				float w = buttonMin > 0f ? buttonMin : i == 0 ? DialogWindow.PrimaryMinWidth : empty;
				ElementData button = DialogLayout.Text(buttons[i].Name, buttons[i].Text, FontRole.Body, false, BodyLine, right - w, buttonTop, w, ButtonElement.NormalHeight, w);
				button.Pad = new[] { 0f, ButtonElement.NormalPadding, 0f, ButtonElement.NormalPadding };
				button.Border = new[] { ButtonElement.BorderWidth, ButtonElement.BorderWidth, ButtonElement.BorderWidth, ButtonElement.BorderWidth };
				button.Text.Flex = true;
				row.Insert(0, button);
				right -= w + DialogWindow.ButtonGap;
			}

			if (leftButton.HasValue)
			{
				// Split: the small button 8 px in at the left, the others as one group at the right
				float smallEmpty = 2f * (ButtonElement.SmallPadding + ButtonElement.BorderWidth);
				float smallTop = footerTop + b + ((DialogWindow.FooterHeight - b - ButtonElement.SmallHeight) / 2f);
				ElementData small = DialogLayout.Text(leftButton.Value.Name, leftButton.Value.Text, FontRole.Small, false, EngineFonts.SizePx(FontRole.Small) * 1.15f, b + DialogWindow.BarPadding, smallTop, smallEmpty, ButtonElement.SmallHeight, smallEmpty);
				small.Pad = new[] { 0f, ButtonElement.SmallPadding, 0f, ButtonElement.SmallPadding };
				small.Border = new[] { ButtonElement.BorderWidth, ButtonElement.BorderWidth, ButtonElement.BorderWidth, ButtonElement.BorderWidth };
				small.Text.Flex = true;
				float groupLeft = row.Count > 0 ? row[0].BoxValues[0] : b + inner - DialogWindow.BarPadding;
				ElementData group = DialogLayout.Node("FooterRight", "row", groupLeft, buttonTop, b + inner - DialogWindow.BarPadding - groupLeft, ButtonElement.NormalHeight);
				group.Gap = new[] { 0f, DialogWindow.ButtonGap };
				group.Align = "center";
				group.Children.AddRange(row);
				footer.Justify = "space-between";
				footer.Pad = new[] { 0f, DialogWindow.BarPadding, 0f, DialogWindow.BarPadding };
				footer.Children.Add(small);
				footer.Children.Add(group);
			}
			else
			{
				footer.Children.AddRange(row);
			}
			root.Children.AddRange(new[] { bar, body, footer });
			root.BoxValues[3] = footerTop + DialogWindow.FooterHeight + b;
			ViewData view = new ViewData { Name = "dialog", Kind = "dialog", SizeValues = new[] { dialogWidth, root.BoxValues[3] }, ProbeValues = new[] { 94f, 112f }, Root = root };
			root.Link(null);
			return view;
		}
	}
}
