using System;

namespace EveOPreview.Services.Implementation
{
	sealed class ProcessInfo : IProcessInfo
	{
		public ProcessInfo(IntPtr handle, string title, int id, bool isEveClient = false)
		{
			this.Handle = handle;
			this.Title = title;
			this.Id = id;
			this.IsEveClient = isEveClient;
		}

		public IntPtr Handle { get; }
		public string Title { get; }
		public int Id { get; }
		public bool IsEveClient { get; }
	}
}