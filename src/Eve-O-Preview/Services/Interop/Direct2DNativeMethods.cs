#if !LINUX
using System;

namespace EveOPreview.Services.Interop
{
	static partial class Direct2DNativeMethods
	{
		// D2D1_FACTORY_TYPE_SINGLE_THREADED (d2d1.h): one factory per painting thread, so no call takes a lock
		public const int D2D1_FACTORY_TYPE_SINGLE_THREADED = 0;

		// DWRITE_FACTORY_TYPE_SHARED (dwrite.h): the process's shared factory and its font cache
		public const int DWRITE_FACTORY_TYPE_SHARED = 0;

		// __uuidof(ID2D1Factory) (d2d1.h)
		public static readonly Guid IID_ID2D1Factory = new Guid("06152247-6f50-465a-9245-118bfd3b6007");

		// __uuidof(IDWriteFactory) (dwrite.h)
		public static readonly Guid IID_IDWriteFactory = new Guid("b859ee5a-d838-4b5b-a2e8-1adc7d93db48");
	}
}
#endif
