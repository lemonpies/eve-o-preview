using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace EveOPreview.View
{
	// A button's look after a change of the colour mode. A Button draws with an adapter it makes the first time it is drawn or measured, for the
	// colour mode of that moment (ButtonBase.Adapter, DarkModeAdapterFactory), and keeps it until its FlatStyle changes: a new handle does not
	// replace it. The dark one draws the button's ForeColor and BackColor only where ButtonBase.ForeColorSet and BackColorSet say so, and
	// ButtonBase sets those on a colour change only while the dark mode is on. A page shown after a switch from the dark theme kept its dark
	// adapters, which drew their own near-white text on the light palette's buttons (lab run r325); earlier the Theme setter styled every page
	// while the dark mode was still on (the presenter sets the colour mode after it), so the flags were set then
	public partial class MainForm
	{
		private static readonly FieldInfo ButtonAdapterField =
			typeof(ButtonBase).GetField("_adapter", BindingFlags.Instance | BindingFlags.NonPublic);

		private static readonly PropertyInfo ButtonForeColorSetProperty =
			typeof(ButtonBase).GetProperty("ForeColorSet", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

		private static readonly PropertyInfo ButtonBackColorSetProperty =
			typeof(ButtonBase).GetProperty("BackColorSet", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

		private static readonly MethodInfo ShouldSerializeForeColorMethod =
			typeof(Control).GetMethod("ShouldSerializeForeColor", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, System.Type.EmptyTypes, null);

		private static readonly MethodInfo ShouldSerializeBackColorMethod =
			typeof(Control).GetMethod("ShouldSerializeBackColor", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, System.Type.EmptyTypes, null);

		// Every button under root, root included, makes its adapter again for the colour mode now, and its two flags are what ButtonBase sets
		// on a colour change in that mode: whether the colour is the button's own (ShouldSerializeForeColor), in the dark mode; in the light
		// mode no adapter reads them, and they are left clear, as on a button made in the light mode. Called once the page is styled for the
		// theme, so the flags follow its new colours however the colour mode and the styling were ordered
		internal static void RenewButtonLooks(Control root)
		{
			List<Control> controls = new List<Control> { root };
			controls.AddRange(MainForm.GetAllControls(root));
#pragma warning disable WFO5001 // Application.IsDarkModeEnabled is experimental in .NET 10; uses native dark mode (plan 10.6)
			bool dark = Application.IsDarkModeEnabled;
#pragma warning restore WFO5001
			HashSet<Control> sizedParents = new HashSet<Control>();
			root.SuspendLayout();
			try
			{
				foreach (Button button in controls.OfType<Button>())
				{
					MainForm.RenewButtonLook(button, dark);
					if (button.AutoSize && (button.Parent != null))
					{
						sizedParents.Add(button.Parent);
					}
				}

				// The two adapters measure a text differently (2 pixels on a short one): lay out the AutoSize buttons' parents while root
				// is suspended so root itself lays out once at the end
				foreach (Control parent in sizedParents)
				{
					parent.PerformLayout();
				}
			}
			finally
			{
				root.ResumeLayout(sizedParents.Count > 0);
			}
		}

		private static void RenewButtonLook(Button button, bool dark)
		{
			ButtonAdapterField?.SetValue(button, null);
			ButtonForeColorSetProperty?.SetValue(button, dark && MainForm.IsOwnColor(button, ShouldSerializeForeColorMethod));
			ButtonBackColorSetProperty?.SetValue(button, dark && MainForm.IsOwnColor(button, ShouldSerializeBackColorMethod));
			button.Invalidate();
		}

		private static bool IsOwnColor(Control control, MethodInfo shouldSerialize)
		{
			return (shouldSerialize != null) && (bool)shouldSerialize.Invoke(control, null);
		}
	}
}
