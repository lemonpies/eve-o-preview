using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.View.Windowless
{
	// The accessibility tree (README section 6,: yes): Windows gets one accessible object per element, built from the same elements the
	// canvas draws: its name (the text in the current language, or an icon-only element's screen-reader name), role, state, value and place,
	// and the keyboard focus. An element with a hidden real control (a text box, a key box) is that control's own accessible object, named as
	// the element, so the hidden box is not a second element. Nothing changes on screen. A change of an element's state, value or selection
	// is told to Windows as its event, for every element a screen reader has reached; its child id finds the element's object again
	// (CanvasAccessibleObject.GetChild)
	public partial class Canvas
	{
		// The ids of the events' child ids: above any index of the canvas's own children
		private const int AccessibleIdBase = 0x10000;

		private readonly Dictionary<Element, ElementAccessibleObject> _accessible = new Dictionary<Element, ElementAccessibleObject>();
		private readonly Dictionary<Element, int> _accessibleIds = new Dictionary<Element, int>();
		private readonly Dictionary<int, Element> _accessibleById = new Dictionary<int, Element>();

		/// <summary>
		/// The accessibility events the canvas raised, in order, while a test records them (the test seam: an unshown window tells Windows
		/// nothing); null in production, which keeps no list
		/// </summary>
		internal List<(AccessibleEvents Event, Element Element)> RaisedAccessibleEvents { get; private set; }

		/// <summary>The test seam that starts recording the raised events (an empty list from here on).</summary>
		internal void RecordAccessibleEvents()
		{
			this.RaisedAccessibleEvents = new List<(AccessibleEvents Event, Element Element)>();
		}

		/// <summary>The child id an element's events carry (its accessible object is the canvas object's child of that id).</summary>
		internal int AccessibleId(Element element)
		{
			if (!this._accessibleIds.TryGetValue(element, out int id))
			{
				id = AccessibleIdBase + this._accessibleIds.Count + this._removedIds;
				this._accessibleIds[element] = id;
				this._accessibleById[id] = element;
			}

			return id;
		}

		private int _removedIds;

		// An element left the canvas: its object and id go (M3)
		private void ForgetAccessible(Element element)
		{
			this._accessible.Remove(element);
			if (this._accessibleIds.TryGetValue(element, out int id))
			{
				this._accessibleIds.Remove(element);
				this._accessibleById.Remove(id);
				this._removedIds++;
			}
		}

		// An element changed on screen: each object a screen reader reached in it tells its changed state, value or selection
		private void AccessibleChanged(Element element)
		{
			if (this._accessible.Count == 0)
			{
				return;
			}

			foreach (Element changed in element.Descendants())
			{
				if (this._accessible.TryGetValue(changed, out ElementAccessibleObject accessible))
				{
					accessible.Notice();
				}
			}
		}

		internal void RaiseAccessible(Element element, AccessibleEvents accessibleEvent)
		{
			this.RaisedAccessibleEvents?.Add((accessibleEvent, element));
			if (this.IsHandleCreated)
			{
				this.AccessibilityNotifyClients(accessibleEvent, this.AccessibleId(element));
			}
		}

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
			if (hidden != null && (!element.OwnsHiddenControl || this.Controls.Contains(hidden)))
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

		// The element a screen reader is told has the focus: the focused element, or the side menu's item its focus mark stands on (the arrows
		// move the mark within the menu, which keeps the canvas's focus: SideMenuElement.Arrow)
		internal static Element AccessibleFocusOf(Element focused)
		{
			return focused is SideMenuElement menu && menu.FocusedItem != null ? menu.FocusedItem : focused;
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
				// An event's child id (RaiseAccessible) finds its element, wherever it stands in the tree
				if (index >= AccessibleIdBase)
				{
					return this._canvas._accessibleById.TryGetValue(index, out Element element) ? this._canvas.AccessibleOf(element) : null;
				}

				List<Element> children = Canvas.AccessibleChildren(this._canvas.Root);
				return index >= 0 && index < children.Count ? this._canvas.AccessibleOf(children[index]) : null;
			}

			public override AccessibleObject GetFocused()
			{
				return this._canvas.FocusedElement != null ? this._canvas.AccessibleOf(Canvas.AccessibleFocusOf(this._canvas.FocusedElement)) : base.GetFocused();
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

			private AccessibleStates _told;
			private string _toldValue;

			public ElementAccessibleObject(Canvas canvas, Element element)
			{
				this._canvas = canvas;
				this.Element = element;
				this._told = Canvas.StatesFor(element);
				this._toldValue = element.Value;
			}

			public Element Element { get; }

			// What changed since the screen reader was last told: the state (a selection too) and the value
			internal void Notice()
			{
				AccessibleStates now = Canvas.StatesFor(this.Element) & ~AccessibleStates.Focused;
				string value = this.Element.Value;
				AccessibleStates was = this._told & ~AccessibleStates.Focused;
				this._told = now;
				if (now != was)
				{
					this._canvas.RaiseAccessible(this.Element, AccessibleEvents.StateChange);
					if ((now & AccessibleStates.Selected) != 0 && (was & AccessibleStates.Selected) == 0)
					{
						this._canvas.RaiseAccessible(this.Element, AccessibleEvents.Selection);
					}
				}

				if (value != this._toldValue)
				{
					this._toldValue = value;
					this._canvas.RaiseAccessible(this.Element, AccessibleEvents.ValueChange);
				}
			}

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
				if (!this.Element.State.HasFlag(ElementStates.Focused))
				{
					return null;
				}

				Element focus = Canvas.AccessibleFocusOf(this.Element);
				return ReferenceEquals(focus, this.Element) ? this : this._canvas.AccessibleOf(focus);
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
