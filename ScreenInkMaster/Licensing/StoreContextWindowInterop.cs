using System;
using System.Runtime.InteropServices;

namespace ScreenInkMaster.Licensing
{
    internal static class StoreContextWindowInterop
    {
        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("3E68D4BD-7135-4D10-8018-9FB6D9F33FA1")]
        private interface IInitializeWithWindow
        {
            void Initialize(IntPtr hwnd);
        }

        public static void Initialize(object storeContext, IntPtr hwnd)
        {
            if (storeContext == null)
                throw new ArgumentNullException(nameof(storeContext));
            if (hwnd == IntPtr.Zero)
                throw new ArgumentException(
                    "A valid owner window handle is required.",
                    nameof(hwnd));

            var initializer = storeContext as IInitializeWithWindow;
            if (initializer == null)
                throw new InvalidOperationException(
                    "StoreContext does not support IInitializeWithWindow.");

            initializer.Initialize(hwnd);
        }
    }
}
