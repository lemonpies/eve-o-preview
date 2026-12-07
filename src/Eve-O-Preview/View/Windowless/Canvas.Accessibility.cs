using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	// The accessibility tree (README section 6,: yes): Windows gets one accessible object per element, built from the same elements the
	// canvas draws: its name (the text in the current language, or an icon-only element's screen-reader name), role, state, value and
	// place, and the keyboard focus. An element with a hidden real control (a text box, a key box) is that control's own accessible
	// object, named as the element, so the hidden box is not a second element. Nothing changes on screen
	public partial class Canvas
	{
		private readonly Dictionary<Element, ElementAccessibleObject> _accessible = new Dictionary<Element, ElementAccessibleObject>();

		protected override AccessibleObject CreateAccessibilityInstance()
		{
			return new CanvasAccessibleObject(this);
		}

		/// <summary>The accessible object of an element (the canvas's own for the root).</summary>
		public AccessibleObject AccessibleOf(Element element)
		{
			if (element == null || ReferenceEquals(element, this.Root))
			{
				return this.AccessibilityObject;
			}

			Control hidden = element.HiddenControl;
			if (hidden != null)
			{
				// A hosted old page keeps its own objects, unchanged (README section 6: exempt until its rebuild)
				if (element.Kind != ElementKind.Host)
				{
					hidden.AccessibleName = element.AccessibleNameText;
					hidden.AccessibleRole = element.Role;
				}

				return hidden.AccessibilityObject;
			}

			if (!this._accessible.TryGetValue(element, out ElementAccessibleObject accessible))
			{
				accessible = new ElementAccessibleObject(this, element);
				this._accessible[element] = accessible;
			}

			return accessible;
		}

		// The children a screen reader sees: the shown ones (a hosted old page is its control's own object)
		private static List<Element> AccessibleChildren(Element element)
		{
			return element.Children.Where(c => c.IsShown).ToList();
		}

		private void FocusMoved()
		{
			if (this.IsHandleCreated)
			{
				// The canvas's own object: a screen reader then asks it for the focus (GetFocused)
				this.AccessibilityNotifyClients(AccessibleEvents.Focus, -1);
			}
		}

		/// <summary>An element's place on the screen, in device px.</summary>
		internal Rectangle ScreenBounds(Element element)
		{
			Rectangle device = this.ToDevice(element.Bounds);
			return this.IsHandleCreated ? this.RectangleToScreen(device) : device;
		}

		internal static AccessibleStates StatesFor(Element element)
		{
			ElementStates states = element.State;
			AccessibleStates accessible = AccessibleStates.None;
			if ((states & ElementStates.Disabled) != 0)
			{
				accessible |= AccessibleStates.Unavailable;
			}
			else if (element.Focusable)
			{
				accessible |= AccessibleStates.Focusable;
			}

			if ((states & ElementStates.Focused) != 0)
			{
				accessible |= AccessibleStates.Focused;
			}

			if ((states & ElementStates.Selected) != 0)
			{
				accessible |= AccessibleStates.Selected;
			}

			if (element.Kind == ElementKind.ListRow || element.Kind == ElementKind.MenuItem)
			{
				accessible |= AccessibleStates.Selectable;
			}

			if ((states & ElementStates.Checked) != 0)
			{
				accessible |= AccessibleStates.Checked;
			}

			if ((states & ElementStates.Pressed) != 0)
			{
				accessible |= AccessibleStates.Pressed;
			}

			if (element.Kind == ElementKind.DropDown || element.Kind == ElementKind.Accordion)
			{
				accessible |= (states & ElementStates.Open) != 0 ? AccessibleStates.Expanded : AccessibleStates.Collapsed;
			}

			if (!element.IsShown)
			{
				accessible |= AccessibleStates.Invisible;
			}

			return accessible;
		}

		private sealed class CanvasAccessibleObject : ControlAccessibleObject
		{
			private readonly Canvas _canvas;

			public CanvasAccessibleObject(Canvas canvas)
				: base(canvas)
			{
				this._canvas = canvas;
			}

			public override int GetChildCount()
			{
				return Canvas.AccessibleChildren(this._canvas.Root).Count;
			}

			public override AccessibleObject GetChild(int index)
			{
				List<Element> children = Canvas.AccessibleChildren(this._canvas.Root);
				return index >= 0 && index < children.Count ? this._canvas.AccessibleOf(children[index]) : null;
			}

			public override AccessibleObject GetFocused()
			{
				return this._canvas.FocusedElement != null ? this._canvas.AccessibleOf(this._canvas.FocusedElement) : base.GetFocused();
			}

			public override AccessibleObject HitTest(int x, int y)
			{
				Point device = this._canvas.IsHandleCreated ? this._canvas.PointToClient(new Point(x, y)) : new Point(x, y);
				return this._canvas.AccessibleOf(this._canvas.HitTest(this._canvas.ToLogical(device)));
			}
		}

		/// <summary>One element as a screen reader sees it.</summary>
		internal sealed class ElementAccessibleObject : AccessibleObject
		{
			private readonly Canvas _canvas;

			public ElementAccessibleObject(Canvas canvas, Element element)
			{
				this._canvas = canvas;
				this.Element = element;
			}

			public Element Element { get; }

			public override string Name
			{
				get => this.Element.AccessibleNameText;
				set
				{
					// A screen reader does not rename an element
				}
			}

			public override AccessibleRole Role => this.Element.Role;

			public override AccessibleStates State => Canvas.StatesFor(this.Element);

			public override string Value
			{
				get => this.Element.Value;
				set
				{
					// Values are changed through the element's own behaviour (a text box's is its hidden control's object)
				}
			}

			public override Rectangle Bounds => this._canvas.ScreenBounds(this.Element);

			public override AccessibleObject Parent => this._canvas.AccessibleOf(this.Element.Parent);

			public override int GetChildCount()
			{
				return Canvas.AccessibleChildren(this.Element).Count;
			}

			public override AccessibleObject GetChild(int index)
			{
				List<Element> children = Canvas.AccessibleChildren(this.Element);
				return index >= 0 && index < children.Count ? this._canvas.AccessibleOf(children[index]) : null;
			}

			public override AccessibleObject GetFocused()
			{
				return this.Element.State.HasFlag(ElementStates.Focused) ? this : null;
			}

			public override AccessibleObject Navigate(AccessibleNavigation navdir)
			{
				List<Element> siblings = this.Element.Parent != null ? Canvas.AccessibleChildren(this.Element.Parent) : new List<Element>();
				int at = siblings.IndexOf(this.Element);
				List<Element> children = Canvas.AccessibleChildren(this.Element);
				switch (navdir)
				{
					case AccessibleNavigation.Next:
					case AccessibleNavigation.Down:
					case AccessibleNavigation.Right:
						return at >= 0 && at + 1 < siblings.Count ? this._canvas.AccessibleOf(siblings[at + 1]) : null;
					case AccessibleNavigation.Previous:
					case AccessibleNavigation.Up:
					case AccessibleNavigation.Left:
						return at > 0 ? this._canvas.AccessibleOf(siblings[at - 1]) : null;
					case AccessibleNavigation.FirstChild:
						return children.Count > 0 ? this._canvas.AccessibleOf(children[0]) : null;
					case AccessibleNavigation.LastChild:
						return children.Count > 0 ? this._canvas.AccessibleOf(children[children.Count - 1]) : null;
					default:
						return null;
				}
			}

			public override void DoDefaultAction()
			{
				if (this.Element.IsLive)
				{
					this.Element.Activate();
				}
			}

			public override void Select(AccessibleSelection flags)
			{
				if ((flags & AccessibleSelection.TakeFocus) != 0)
				{
					this._canvas.FocusElement(this.Element);
				}
			}
		}
	}
}
