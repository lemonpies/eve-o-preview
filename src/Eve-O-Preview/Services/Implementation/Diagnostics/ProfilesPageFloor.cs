using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EveOPreview.Services.Diagnostics
{
	// Keeps the Profiles page tall enough for its profile list (review finding 1). The Files and logs card is docked at the page's
	// bottom and takes what it needs; the list fills what is left, so in a short window it had no height at all. The page host scrolls
	// a page that is shorter than its MinimumSize (MainForm.UpdatePageHostLayout), so this raises that height to everything the page
	// needs besides the list, plus a few rows for the list: a short window scrolls the page, and the list stays usable
	sealed class ProfilesPageFloor
	{
		// The rows of the profile list that stay visible however short the window is
		internal const int ListRows = 4;

		private readonly UserControl _page;
		private readonly Control _profilesGroup;
		private readonly ListBox _list;
		private readonly Control[] _cardsBesidesTheGroup;
		private readonly int _floorHeight;
		private readonly Action _pageChanged;

		// The page, its Profiles card, the list inside that card, the other docked parts of the page (top line, gap, Files and logs card),
		// the page's lowest height before this class raises it, and what to run when the height changed (the host's layout)
		public ProfilesPageFloor(UserControl page, Control profilesGroup, ListBox list, Control[] cardsBesidesTheGroup, int floorHeight, Action pageChanged)
		{
			this._page = page;
			this._profilesGroup = profilesGroup;
			this._list = list;
			this._cardsBesidesTheGroup = cardsBesidesTheGroup;
			this._floorHeight = floorHeight;
			this._pageChanged = pageChanged;

			foreach (Control card in cardsBesidesTheGroup.Concat(profilesGroup.Controls.Cast<Control>().Where(control => control != list)))
			{
				card.SizeChanged += (sender, e) => this.Update();
			}
		}

		// The height the page needs: the page's padding, every part of it but the Profiles card, that card's own frame and parts but the
		// list, and the list's rows
		internal int NeededHeight()
		{
			int needed = this._page.Padding.Vertical;
			needed += this._cardsBesidesTheGroup.Sum(card => card.Height);
			needed += this._profilesGroup.Height - this._profilesGroup.DisplayRectangle.Height;
			needed += this._profilesGroup.Controls.Cast<Control>().Where(control => control != this._list).Sum(control => control.Height);
			needed += (this._list.ItemHeight * ProfilesPageFloor.ListRows) + (this._list.Height - this._list.ClientSize.Height);
			return needed;
		}

		// Sets the page's MinimumSize height; nothing happens while the height is the same, so the layout it causes can't loop
		internal void Update()
		{
			int height = Math.Max(this._floorHeight, this.NeededHeight());
			if (this._page.MinimumSize.Height == height)
			{
				return;
			}

			this._page.MinimumSize = new Size(this._page.MinimumSize.Width, height);
			this._pageChanged?.Invoke();
		}
	}
}
