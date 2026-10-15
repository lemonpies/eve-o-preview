using MediatR;
using System.Runtime.InteropServices;

namespace EveOPreview.Services.Interop
{
    // Definition for Window Animation Structure
    [StructLayout(LayoutKind.Sequential)]
    struct ANIMATIONINFO
    {
        public uint cbSize;
        public int iMinAnimate;
    }
}
