using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;

namespace EveOPreview.View.Windowless
{
	/// <summary>Every icon, symbol and small glyph the mock-ups draw, by name.</summary>
	public enum IconName
	{
		// The side menu (i-gen, i-char, i-prev, i-intel, i-prof, i-setup, i-about); the Previews page uses 04-overlay
		MenuGeneral,
		MenuCharacters,
		MenuPreviews,
		MenuIntel,
		MenuProfiles,
		MenuSetup,
		MenuAbout,
		// glyphs/svg (i-cycle and every other i-<name>)
		Cycle,
		App,
		ArrowDown,
		ArrowRight,
		Copy,
		Eye,
		Folder,
		Keycap,
		Lock,
		Plus,
		Reset,
		Remove,
		Search,
		Star,
		Trash,
		Unlock,
		Warn,
		Window,
		// The shared states sheet's own symbols: i-gear, i-nav-ch, i-font, i-drop, and the cycle group's "excluded" mark
		Gear,
		NavCharacter,
		Font,
		Drop,
		CycleExcluded,
		// The floating Intel and Dotlan buttons (i-btn-intel, i-btn-dotlan)
		IntelButton,
		IntelButtonPressed,
		DotlanButton,
		DotlanButtonPressed,
		// The home-style status markers (mk-<name>)
		MarkerAggression,
		MarkerAmmo,
		MarkerAutopilot,
		MarkerBounty,
		MarkerDecloak,
		MarkerDidntWarp,
		MarkerDisconnected,
		MarkerFleetRegroup,
		MarkerFleetWarp,
		MarkerInvites,
		MarkerRatting,
		MarkerUnderFire,
		// The mock-ups' font glyphs, drawn as the browser drew them on whole px: the small "×" of a close button and a key box, the title bar's
		// "−" and a drop-down's "▼"
		Cross,
		Minimize,
		DropArrow,
	}

	/// <summary>
	/// The official CCP symbols the mock-ups use (.ccp-scram, .ccp-disr, .ccp-neut, .ccp-nosf), and the ECM jammer's for the ECM jammed
	/// status: pictures, 64 x 64 only
	/// </summary>
	public enum PictureName
	{
		CcpScrambler,
		CcpDisruptor,
		CcpNeutralizer,
		CcpNosferatu,
		CcpEcm,
	}

	/// <summary>
	/// The one icon registry (README section 6): each icon defined once, read from its source file in Icons/ (built into EVE-O as a
	/// resource), and drawn crisp at every scale into the square a page gives it, in the colour of the place it stands in. A page names an
	/// icon, never draws its own copy. The logo is EVE-O's original icon (original-icon.ico), used top left, in the taskbar and in the tray
	/// (README section 5)
	/// </summary>
	public static class IconRegistry
	{
		private const string ResourcePrefix = "EveOPreview.Windowless.Icons.";

		/// <summary>The source file of each vector icon, under Icons/.</summary>
		public static readonly IReadOnlyDictionary<IconName, string> Files = new Dictionary<IconName, string>
		{
			[IconName.MenuGeneral] = "sidemenu/svg/01-general-normal.svg",
			[IconName.MenuCharacters] = "sidemenu/svg/02-characters-normal.svg",
			[IconName.MenuPreviews] = "sidemenu/svg/04-overlay-normal.svg",
			[IconName.MenuIntel] = "sidemenu/svg/05-intel-normal.svg",
			[IconName.MenuProfiles] = "sidemenu/svg/06-profiles-normal.svg",
			[IconName.MenuSetup] = "sidemenu/svg/07-setup-normal.svg",
			[IconName.MenuAbout] = "sidemenu/svg/08-about-normal.svg",
			[IconName.Cycle] = "glyphs/svg/cycle.svg",
			[IconName.App] = "glyphs/svg/app.svg",
			[IconName.ArrowDown] = "glyphs/svg/arr-d.svg",
			[IconName.ArrowRight] = "glyphs/svg/arr-r.svg",
			[IconName.Copy] = "glyphs/svg/copy.svg",
			[IconName.Eye] = "glyphs/svg/eye.svg",
			[IconName.Folder] = "glyphs/svg/folder.svg",
			[IconName.Keycap] = "glyphs/svg/keycap.svg",
			[IconName.Lock] = "glyphs/svg/lock.svg",
			[IconName.Plus] = "glyphs/svg/plus.svg",
			[IconName.Reset] = "glyphs/svg/reset.svg",
			[IconName.Remove] = "glyphs/svg/rm.svg",
			[IconName.Search] = "glyphs/svg/search.svg",
			[IconName.Star] = "glyphs/svg/star.svg",
			[IconName.Trash] = "glyphs/svg/trash.svg",
			[IconName.Unlock] = "glyphs/svg/unlock.svg",
			[IconName.Warn] = "glyphs/svg/warn.svg",
			[IconName.Window] = "glyphs/svg/win.svg",
			[IconName.Gear] = "glyphs/svg/gear.svg",
			[IconName.NavCharacter] = "glyphs/svg/nav-ch.svg",
			[IconName.Font] = "glyphs/svg/font.svg",
			[IconName.Drop] = "glyphs/svg/drop.svg",
			[IconName.CycleExcluded] = "glyphs/svg/cycle-excl.svg",
			[IconName.IntelButton] = "intel-dotlan/svg/intel-unpressed.svg",
			[IconName.IntelButtonPressed] = "intel-dotlan/svg/intel-pressed.svg",
			[IconName.DotlanButton] = "intel-dotlan/svg/dotlan-unpressed.svg",
			[IconName.DotlanButtonPressed] = "intel-dotlan/svg/dotlan-pressed.svg",
			[IconName.MarkerAggression] = "markers/svg/aggression.svg",
			[IconName.MarkerAmmo] = "markers/svg/ammo.svg",
			[IconName.MarkerAutopilot] = "markers/svg/autopilot.svg",
			[IconName.MarkerBounty] = "markers/svg/bounty.svg",
			[IconName.MarkerDecloak] = "markers/svg/decloak.svg",
			[IconName.MarkerDidntWarp] = "markers/svg/didnt_warp.svg",
			[IconName.MarkerDisconnected] = "markers/svg/disconnected.svg",
			[IconName.MarkerFleetRegroup] = "markers/svg/fleet_regroup.svg",
			[IconName.MarkerFleetWarp] = "markers/svg/fleet_warp.svg",
			[IconName.MarkerInvites] = "markers/svg/invites.svg",
			[IconName.MarkerRatting] = "markers/svg/ratting.svg",
			[IconName.MarkerUnderFire] = "markers/svg/under_fire.svg",
		};

		/// <summary>The source file of each picture, under Icons/.</summary>
		public static readonly IReadOnlyDictionary<PictureName, string> PictureFiles = new Dictionary<PictureName, string>
		{
			[PictureName.CcpScrambler] = "markers/ccp/Icon_warp_scrambler_i_centered.png",
			[PictureName.CcpDisruptor] = "markers/ccp/Icon_warp_disruptor_i_centered.png",
			[PictureName.CcpNeutralizer] = "markers/ccp/Icon_energy_neutralizer_i_centered.png",
			[PictureName.CcpNosferatu] = "markers/ccp/nosfer_centered.png",
			[PictureName.CcpEcm] = "markers/ccp/Icon_ecm_jammer_i_centered.png",
		};

		/// <summary>
		/// The drawn "×"'s and "−"'s size in px at 100 % (the mock-up's "×" 6 x 5, "−" 6 x 1); a "▼" is as large as its font size draws it
		/// (DrawnGlyph)
		/// </summary>
		public const int CrossWidth = 6;
		public const int CrossHeight = 5;

		private static readonly object Gate = new object();
		private static readonly Dictionary<IconName, SvgIcon> Parsed = new Dictionary<IconName, SvgIcon>();

		/// <summary>The resource name of a file under Icons/ (the project builds each in under this name).</summary>
		public static string ResourceName(string file)
		{
			return ResourcePrefix + file.Replace('/', '\\');
		}

		/// <summary>
		/// The resource name of a file under Icons/ as a build on Linux makes it: the project joins a file's folders with the build host's
		/// separator (%(RecursiveDir)), a slash there, where a build on Windows joins them with a backslash (ResourceName)
		/// </summary>
		public static string HostResourceName(string file)
		{
			return ResourcePrefix + file.Replace('\\', '/');
		}

		private static Stream Open(string file)
		{
			return IconRegistry.Open(file, typeof(IconRegistry).Assembly.GetManifestResourceStream);
		}

		/// <summary>
		/// A file under Icons/ from the resources (resources: the stream of a name, or null): under the name a build on Windows gives it, or
		/// under the one a build on Linux gives it, so the icons are found whichever host built EVE-O
		/// </summary>
		internal static Stream Open(string file, Func<string, Stream> resources)
		{
			string resource = IconRegistry.ResourceName(file);
			Stream stream = resources(resource) ?? resources(IconRegistry.HostResourceName(file));
			return stream ?? throw new InvalidOperationException($"the icon source {resource} is not built into EVE-O");
		}

		/// <summary>The vector icon of a name (read once from its source).</summary>
		public static SvgIcon Vector(IconName icon)
		{
			lock (IconRegistry.Gate)
			{
				if (!IconRegistry.Parsed.TryGetValue(icon, out SvgIcon parsed))
				{
					if (!IconRegistry.Files.TryGetValue(icon, out string file))
					{
						throw new ArgumentException($"{icon} is a drawn glyph, not a vector icon", nameof(icon));
					}

					using (Stream stream = IconRegistry.Open(file))
					{
						parsed = SvgIcon.Parse(stream);
					}

					IconRegistry.Parsed[icon] = parsed;
				}

				return parsed;
			}
		}

		/// <summary>
		/// Draws an icon into a device rectangle in a colour. A vector icon fills the square; a drawn glyph stands at the rectangle's top left at
		/// the scale of the rectangle's width to the glyph's own (6 px at 100 %). Tinted, a vector icon of several colours takes the colour too
		/// (SvgIcon.Draw)
		/// </summary>
		public static void Draw(Graphics g, IconName icon, Rectangle device, Color colour, bool tinted = false)
		{
			switch (icon)
			{
				case IconName.Cross:
					IconRegistry.DrawCross(g, device, colour);
					return;
				case IconName.Minimize:
					IconRegistry.DrawBar(g, device.Left, device.Top, device.Width / (float)CrossWidth, colour);
					return;
				case IconName.DropArrow:
					IconRegistry.DrawArrow(g, device, colour);
					return;
				default:
					IconRegistry.Vector(icon).Draw(g, device, colour, tinted);
					return;
			}
		}

		/// <summary>
		/// Draws a vector icon's halo into a device rectangle: its shapes in a colour, grown by width device px on every side (a marker slot's
		/// icon under 02's drop-shadow; the drawn glyphs of the title bar and drop-down never stand in a slot)
		/// </summary>
		public static void DrawHalo(Graphics g, IconName icon, Rectangle device, Color colour, float width)
		{
			IconRegistry.Vector(icon).DrawHalo(g, device, colour, width);
		}

		/// <summary>
		/// The mock-up's small "×" as the browser drew it (F3, F4): 6 x 5 px, two 2 px arms stepping 1 px a row and meeting in the middle
		/// row, solid to their tips, on whole px (CrossArms). Any larger, two smooth diagonal strokes (CrossStrokes): the steps showed as
		/// stairs from 125 % up
		/// </summary>
		private static void DrawCross(Graphics g, Rectangle device, Color colour)
		{
			if (device.Width > CrossWidth)
			{
				IconRegistry.DrawCrossStrokes(g, device, colour);
				return;
			}

			using (SolidBrush brush = new SolidBrush(colour))
			{
				foreach (Rectangle arm in IconRegistry.CrossArms(device))
				{
					PaintTarget.FillRectangle(g, brush, arm);
				}
			}
		}

		// Both strokes in one path, so a see-through colour is no darker where they cross
		private static void DrawCrossStrokes(Graphics g, Rectangle device, Color colour)
		{
			(PointF[] falling, PointF[] rising, float width) = IconRegistry.CrossStrokes(device);
			SmoothingMode smoothing = g.SmoothingMode;
			PixelOffsetMode offset = g.PixelOffsetMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.PixelOffsetMode = PixelOffsetMode.Half;
			using (GraphicsPath path = new GraphicsPath())
			using (Pen pen = new Pen(colour, width) { StartCap = LineCap.Round, EndCap = LineCap.Round })
			{
				path.AddLines(falling);
				path.StartFigure();
				path.AddLines(rising);
				PaintTarget.DrawPath(g, pen, path);
			}

			g.PixelOffsetMode = offset;
			g.SmoothingMode = smoothing;
		}

		// The "×"'s stroke in px at 100 %: over the scales it is as heavy as the stepped arms look at 100 %
		private const float CrossStroke = 1.25f;

		/// <summary>
		/// The two strokes of a "×" larger than its 100 % size, from corner to corner of its device rectangle: their round ends reach its edges
		/// and no further, each stroke is the other's mirror left to right and top to bottom, and their width follows the scale
		/// </summary>
		internal static (PointF[] Falling, PointF[] Rising, float Width) CrossStrokes(Rectangle device)
		{
			float width = CrossStroke * device.Width / CrossWidth;
			RectangleF ends = RectangleF.Inflate(device, -width / 2f, -width / 2f);
			return (new[] { new PointF(ends.Left, ends.Top), new PointF(ends.Right, ends.Bottom) }, new[] { new PointF(ends.Left, ends.Bottom), new PointF(ends.Right, ends.Top) }, width);
		}

		/// <summary>
		/// The rectangles the "×" fills in its device rectangle, a row at a time: each row's left and right arm, on whole px and mirrored
		/// exactly left to right and top to bottom at any scale (at 125 % and 150 % the arms came out uneven). Each edge is snapped from the
		/// nearer side, so the right arm and the lower rows are the mirror of the left arm and the upper rows
		/// </summary>
		public static IEnumerable<Rectangle> CrossArms(Rectangle device)
		{
			float sx = device.Width / (float)CrossWidth;
			float sy = device.Height / (float)CrossHeight;
			int Snap(float value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
			int arm = Math.Max(1, Snap(2f * sx));
			int middle = CrossHeight / 2;
			for (int row = 0; row < CrossHeight; row++)
			{
				int step = Math.Min(row, CrossHeight - 1 - row);
				int x = Snap(step * sx);
				// The rows above the middle from the top, the ones below as their mirror from the bottom, the middle row between them
				int top = row <= middle ? Snap(row * sy) : device.Height - Snap((CrossHeight - row) * sy);
				int bottom = row < middle ? Snap((row + 1) * sy) : row == middle ? device.Height - Snap(middle * sy) : device.Height - Snap((CrossHeight - 1 - row) * sy);
				yield return new Rectangle(device.Left + x, device.Top + top, arm, bottom - top);
				yield return new Rectangle(device.Right - x - arm, device.Top + top, arm, bottom - top);
			}
		}

		// The mock-up's title-bar "−" (F4): a 6 x 1 px bar on whole px
		private static void DrawBar(Graphics g, float left, float top, float scale, Color colour)
		{
			using (SolidBrush brush = new SolidBrush(colour))
			{
				PaintTarget.FillRectangle(g, brush, left, top, CrossWidth * scale, scale);
			}
		}

		// The mock-up's "▼": a filled triangle across the top of the box, its point at the bottom's middle, the box's edges on px edges
		// (PixelOffsetMode.Half: at the px centres its ink spread over a column and a row more)
		private static void DrawArrow(Graphics g, RectangleF r, Color colour)
		{
			SmoothingMode smoothing = g.SmoothingMode;
			PixelOffsetMode offset = g.PixelOffsetMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.PixelOffsetMode = PixelOffsetMode.Half;
			using (SolidBrush brush = new SolidBrush(colour))
			{
				PaintTarget.FillPolygon(g, brush, new[] { new PointF(r.Left, r.Top), new PointF(r.Right, r.Top), new PointF(r.Left + (r.Width / 2f), r.Bottom) });
			}

			g.PixelOffsetMode = offset;
			g.SmoothingMode = smoothing;
		}

		/// <summary>A picture at its one size (64 x 64): the caller disposes it.</summary>
		public static Bitmap Picture(PictureName picture)
		{
			using (Stream stream = IconRegistry.Open(IconRegistry.PictureFiles[picture]))
			using (Bitmap read = new Bitmap(stream))
			{
				// A copy: a Bitmap made from a stream needs the stream for its life
				return new Bitmap(read);
			}
		}

		/// <summary>EVE-O's original icon at the system's default size (a window's and the tray's icon): the caller disposes it.</summary>
		public static Icon Logo()
		{
			using (Stream stream = IconRegistry.Open("original-icon.ico"))
			{
				return new Icon(stream);
			}
		}

		/// <summary>EVE-O's original icon at a size (the window's top left, the taskbar, the tray): the caller disposes it.</summary>
		public static Icon Logo(Size size)
		{
			using (Stream stream = IconRegistry.Open("original-icon.ico"))
			{
				return new Icon(stream, size);
			}
		}
	}
}
