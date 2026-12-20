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

		// The text nodes whose text holds run-time names (SetNodeText's name part): they never take a second line
		private readonly HashSet<string> _nodeNames = new HashSet<string>(StringComparer.Ordinal);

		// The nodes whose given text carries the record's run markers ({1}…{/1}, its user values escaped by the page): SetNodeRunText
		private readonly HashSet<string> _nodeMarked = new HashSet<string>(StringComparer.Ordinal);

		/// <summary>
		/// Sets the text of a node with the markers of its recorded runs (01's title: "{1}name{/1}"): the page escapes its user values
		/// (TextRuns.Escape), so the name stands in its run, which cuts itself with "…" (runEllipsis)
		/// </summary>
		internal void SetNodeRunText(string node, string text)
		{
			bool was = this._nodeMarked.Contains(node);
			this._nodeMarked.Add(node);
			if (was && this._nodeTexts.TryGetValue(node, out string current) && current == text)
			{
				return;
			}

			this._nodeTexts[node] = text;
			this._nodeNames.Remove(node);
			this.LayOut();
		}

		/// <summary>Raised after each layout pass, once every element took its new bounds (and the work that waited for the pass ran).</summary>
		public event EventHandler LayoutDone;

		/// <summary>
		/// Sets the whole text of a text node laid out from data (a runtime table cell, TableRows): user data, measured and cut with "…" where
		/// its box ends, as a slot's value is (SetSlot); null gives the node its recorded text back
		/// </summary>
		internal void SetNodeText(string node, string text, string namePart = null)
		{
			if (text == null)
			{
				this._nodeMarked.Remove(node);
				if (this._nodeTexts.Remove(node) | this._nodeNames.Remove(node))
				{
					this.LayOut();
				}

				return;
			}

			this._nodeMarked.Remove(node);
			bool named = namePart != null;
			if (this._nodeTexts.TryGetValue(node, out string was) && was == text && this._nodeNames.Contains(node) == named)
			{
				return;
			}

			this._nodeTexts[node] = text;
			if (named)
			{
				this._nodeNames.Add(node);
			}
			else
			{
				this._nodeNames.Remove(node);
			}

			this.LayOut();
		}

		private void RaiseLayoutDone()
		{
			this.LayoutDone?.Invoke(this, EventArgs.Empty);
		}
	}
}
