#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace RiftRivet
{
    internal static class MacWindowSizing
    {
        const string ObjC = "/usr/lib/libobjc.A.dylib";

        [StructLayout(LayoutKind.Sequential)]
        struct NSSize
        {
            public double width, height;
        }

        [DllImport(ObjC)] static extern IntPtr objc_getClass(string name);
        [DllImport(ObjC)] static extern IntPtr sel_registerName(string name);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")]
        static extern IntPtr GetObject(IntPtr receiver, IntPtr selector);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")]
        static extern void SetSize(IntPtr receiver, IntPtr selector, NSSize size);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static async void Configure()
        {
            var app = GetObject(objc_getClass("NSApplication"), sel_registerName("sharedApplication"));
            var mainWindow = sel_registerName("mainWindow");
            var exit = Application.exitCancellationToken;
            IntPtr window;
            while ((window = GetObject(app, mainWindow)) == IntPtr.Zero)
            {
                await Awaitable.NextFrameAsync();
                if (exit.IsCancellationRequested) return;
            }

            // AppKit constrains the drawable content, excluding the title bar.
            SetSize(window, sel_registerName("setContentAspectRatio:"), new NSSize { width = 16, height = 10 });
        }
    }
}
#endif
