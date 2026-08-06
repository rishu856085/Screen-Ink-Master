using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace ScreenInkMaster.PowerPoint
{
    /// <summary>
    /// Late-bound adapter for an already running PowerPoint instance.
    /// Office PIAs are not referenced or distributed.
    /// </summary>
    public sealed class LateBoundPowerPointAutomation : IPowerPointAutomation
    {
        private const int MsoTrue = -1;
        private const int MsoFalse = 0;

        private object _application;
        private object _presentation;

        public bool TryAttach()
        {
            if (_application != null)
            {
                return RefreshPresentationReference();
            }

            try
            {
                _application = Marshal.GetActiveObject("PowerPoint.Application");
                return RefreshPresentationReference();
            }
            catch (COMException)
            {
                Detach();
                return false;
            }
            catch (InvalidCastException)
            {
                Detach();
                return false;
            }
        }

        public bool IsAttached => _application != null && _presentation != null;

        public bool IsSlideShowRunning
        {
            get
            {
                if (!TryEnsureAttached())
                {
                    return false;
                }

                try
                {
                    dynamic app = _application;
                    return GetCount(app.SlideShowWindows) >= 1;
                }
                catch (COMException)
                {
                    return false;
                }
                catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
                {
                    return false;
                }
            }
        }

        public string PresentationName
        {
            get
            {
                if (!TryEnsureAttached())
                {
                    return string.Empty;
                }

                try
                {
                    dynamic presentation = _presentation;
                    return Convert.ToString(presentation.Name) ?? string.Empty;
                }
                catch (COMException)
                {
                    return string.Empty;
                }
                catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
                {
                    return string.Empty;
                }
            }
        }

        public int SlideCount
        {
            get
            {
                if (!TryEnsureAttached())
                {
                    return 0;
                }

                try
                {
                    dynamic presentation = _presentation;
                    return GetCount(presentation.Slides);
                }
                catch (COMException)
                {
                    return 0;
                }
                catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
                {
                    return 0;
                }
            }
        }

        public int CurrentSlideNumber
        {
            get
            {
                if (!TryEnsureAttached())
                {
                    return 0;
                }

                try
                {
                    dynamic app = _application;
                    if (GetCount(app.SlideShowWindows) >= 1)
                    {
                        dynamic view = app.SlideShowWindows[1].View;
                        return Math.Max(0, Convert.ToInt32(view.CurrentShowPosition));
                    }

                    dynamic window = app.ActiveWindow;
                    dynamic selection = window.Selection;
                    dynamic slideRange = selection.SlideRange;
                    return Math.Max(0, Convert.ToInt32(slideRange.SlideNumber));
                }
                catch (COMException)
                {
                    return 0;
                }
                catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
                {
                    return 0;
                }
            }
        }

        public bool TryNextSlide()
        {
            return TrySlideNavigation(view => view.Next());
        }

        public bool TryPreviousSlide()
        {
            return TrySlideNavigation(view => view.Previous());
        }

        public bool TryGotoSlide(int slideNumber)
        {
            if (slideNumber <= 0)
            {
                return false;
            }

            return TrySlideNavigation(view => view.GotoSlide(slideNumber));
        }

        public IReadOnlyList<int> GetHiddenSlides()
        {
            var hidden = new List<int>();
            if (!TryEnsureAttached())
            {
                return hidden;
            }

            try
            {
                dynamic presentation = _presentation;
                int count = GetCount(presentation.Slides);
                for (int i = 1; i <= count; i++)
                {
                    dynamic slide = presentation.Slides[i];
                    dynamic transition = slide.SlideShowTransition;
                    if (Convert.ToInt32(transition.Hidden) == MsoTrue)
                    {
                        hidden.Add(i);
                    }
                }
            }
            catch (COMException)
            {
            }
            catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
            {
            }

            return hidden;
        }

        public bool TryUnhideSlide(int slideNumber)
        {
            if (slideNumber <= 0 || !TryEnsureAttached())
            {
                return false;
            }

            try
            {
                dynamic presentation = _presentation;
                dynamic slide = presentation.Slides[slideNumber];
                slide.SlideShowTransition.Hidden = MsoFalse;
                return true;
            }
            catch (COMException)
            {
                return false;
            }
            catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
            {
                return false;
            }
        }

        public void Detach()
        {
            ReleaseComObject(_presentation);
            ReleaseComObject(_application);
            _presentation = null;
            _application = null;
        }

        public PowerPointAutomationSnapshot CaptureSnapshot()
        {
            if (!TryAttach())
            {
                return PowerPointAutomationSnapshot.Unattached;
            }

            var snapshot = new PowerPointAutomationSnapshot
            {
                IsAttached = IsAttached,
                IsSlideShowRunning = IsSlideShowRunning,
                PresentationName = PresentationName,
                SlideCount = SlideCount,
                CurrentSlideNumber = CurrentSlideNumber,
                HiddenSlides = GetHiddenSlides()
            };

            if (IsAttached)
            {
                try
                {
                    dynamic presentation = _presentation;
                    dynamic pageSetup = presentation.PageSetup;
                    snapshot.SlideWidth = Convert.ToDouble(pageSetup.SlideWidth);
                    snapshot.SlideHeight = Convert.ToDouble(pageSetup.SlideHeight);
                }
                catch (COMException)
                {
                }
                catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
                {
                }
            }

            return snapshot;
        }

        public bool TryStartSlideShow()
        {
            if (!TryEnsureAttached())
            {
                return false;
            }

            try
            {
                dynamic presentation = _presentation;
                dynamic settings = presentation.SlideShowSettings;
                settings.Run();
                return true;
            }
            catch (COMException)
            {
                return false;
            }
            catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
            {
                return false;
            }
        }

        public bool TryExitSlideShow()
        {
            if (!TryEnsureAttached())
            {
                return false;
            }

            try
            {
                dynamic app = _application;
                if (GetCount(app.SlideShowWindows) < 1)
                {
                    return false;
                }

                dynamic view = app.SlideShowWindows[1].View;
                view.Exit();
                return true;
            }
            catch (COMException)
            {
                return false;
            }
            catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
            {
                return false;
            }
        }

        public bool TryShowSlideNavigation()
        {
            if (!TryEnsureAttached())
            {
                return false;
            }

            try
            {
                dynamic app = _application;
                if (GetCount(app.SlideShowWindows) < 1)
                {
                    return false;
                }

                dynamic navigation = app.SlideShowWindows[1].SlideNavigation;
                navigation.Visible = MsoTrue;
                return true;
            }
            catch (COMException)
            {
                return false;
            }
            catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
            {
                return false;
            }
        }

        public bool TryActivateSlideShowWindow()
        {
            if (!TryEnsureAttached())
            {
                return false;
            }

            try
            {
                dynamic app = _application;
                if (GetCount(app.SlideShowWindows) < 1)
                {
                    return false;
                }

                app.SlideShowWindows[1].Activate();
                return true;
            }
            catch (COMException)
            {
                return false;
            }
            catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
            {
                return false;
            }
        }

        private bool TrySlideNavigation(Action<dynamic> navigate)
        {
            if (!TryEnsureAttached())
            {
                return false;
            }

            try
            {
                dynamic app = _application;
                if (GetCount(app.SlideShowWindows) < 1)
                {
                    return false;
                }

                dynamic window = app.SlideShowWindows[1];
                window.Activate();
                dynamic view = window.View;
                navigate(view);
                return true;
            }
            catch (COMException)
            {
                return false;
            }
            catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
            {
                return false;
            }
        }

        private bool TryEnsureAttached()
        {
            if (_application == null)
            {
                return TryAttach();
            }

            return RefreshPresentationReference();
        }

        private bool RefreshPresentationReference()
        {
            if (_application == null)
            {
                return false;
            }

            try
            {
                dynamic app = _application;
                dynamic activePresentation = app.ActivePresentation;
                if (activePresentation == null)
                {
                    ReleaseComObject(_presentation);
                    _presentation = null;
                    return false;
                }

                if (!ReferenceEquals(_presentation, activePresentation))
                {
                    ReleaseComObject(_presentation);
                    _presentation = activePresentation;
                }

                return true;
            }
            catch (COMException)
            {
                ReleaseComObject(_presentation);
                _presentation = null;
                return false;
            }
            catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
            {
                ReleaseComObject(_presentation);
                _presentation = null;
                return false;
            }
        }

        private static int GetCount(object collection)
        {
            if (collection == null)
            {
                return 0;
            }

            dynamic dynamicCollection = collection;
            return Convert.ToInt32(dynamicCollection.Count);
        }

        private static void ReleaseComObject(object comObject)
        {
            if (comObject == null)
            {
                return;
            }

            try
            {
                Marshal.FinalReleaseComObject(comObject);
            }
            catch (InvalidComObjectException)
            {
            }
        }
    }
}
