using System;
using System.Collections.Generic;

namespace EveOPreview.View.Windowless
{
	/// <summary>
	/// What a page's live states need from the canvas: a text node's whole text given at run time (a table row's cell, laid out as user data),
	/// and a notice after each layout pass (a dialog that hosts a page's states takes the size of the state it shows: DialogWindow.HostStates)
	/// </summary>
	public partial class Canvas
	{
		// The text each node shows in place of its recorded one, by node name (SetNodeText)
		private readonly Dictionary<string, string> _nodeTexts = new Dictionary<string, string>();

		/// <summary>Raised after each layout pass, once every element took its new bounds (and the work that waited for the pass ran).</summary>
		public event EventHandler LayoutDone;

		/// <summary>
		/// Sets the whole text of a text node laid out from data (a runtime table cell, TableRows): user data, measured and cut with "…" where
		/// its box ends, as a slot's value is (SetSlot); null gives the node its recorded text back
		/// </summary>
		internal void SetNodeText(string node, string text)
		{
			if (text == null)
			{
				if (this._nodeTexts.Remove(node))
				{
					this.LayOut();
				}

				return;
			}

			if (this._nodeTexts.TryGetValue(node, out string was) && was == text)
			{
				return;
			}

			this._nodeTexts[node] = text;
			this.LayOut();
		}

		private void RaiseLayoutDone()
		{
			this.LayoutDone?.Invoke(this, EventArgs.Empty);
		}
	}
}
