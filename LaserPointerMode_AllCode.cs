// ╔══════════════════════════════════════════════════════════════════════════════╗
// ║  LASER POINTER MODE - COMPLETE REUSABLE CODE                               ║
// ║  Copy this to any WPF (.NET Framework 4.5+) project with InkCanvas.        ║
// ║  Dependencies: System.Windows.Controls (InkCanvas), System.Timers          ║
// ╚══════════════════════════════════════════════════════════════════════════════╝
//
// HOW IT WORKS:
//   1. User draws on InkCanvas normally
//   2. When laser mode is ON, each new stroke gets a "fade timer"
//   3. After the chosen delay (3s to 5min), stroke fades out with smooth animation
//   4. After fade completes, stroke is removed from canvas (no undo history)
//   5. This simulates a laser pointer presentation effect
//
// STRUCTURE:
//   PART 1 — C# Logic (fields, methods — paste into your MainWindow.xaml.cs)
//   PART 2 — XAML UI (toolbar button + settings popup)
//   PART 3 — Integration Guide (how to wire it up)
//
// ════════════════════════════════════════════════════════════════════════════════

using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

// ════════════════════════════════════════════════════════════════════════════════
// PART 1: C# LOGIC — Paste into your MainWindow.xaml.cs (or a partial class)
// ════════════════════════════════════════════════════════════════════════════════

namespace YourProject
{
    public partial class MainWindow : Window
    {
        // ─────────────────────────────────────────────────────────────────────
        // FIELDS
        // ─────────────────────────────────────────────────────────────────────

        private bool isLaserPointerMode = false;
        private int laserFadeTimeMs = 3000; // default 3 seconds delay before fade starts
        private readonly List<System.Timers.Timer> laserTimers = new List<System.Timers.Timer>();

        /// <summary>
        /// Suppresses undo/redo history tracking while laser strokes fade out.
        /// Set this to true before programmatically changing stroke properties,
        /// and check it in your StrokesChanged / DrawingAttributesChanged handlers.
        /// </summary>
        private bool isLaserFadingInProgress = false;

        /// <summary>How long the fade-out animation itself takes (ms).</summary>
        private const int LaserFadeAnimationMs = 700;

        /// <summary>Frame interval for the fade animation (~60 fps).</summary>
        private const int LaserFadeFrameMs = 16;

        // ─────────────────────────────────────────────────────────────────────
        // UI EVENT HANDLERS
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Toggles the laser settings popup when user clicks the laser button.
        /// </summary>
        private void BorderLaserPointer_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (BorderLaserPointerSettings.Visibility == Visibility.Visible)
            {
                BorderLaserPointerSettings.Visibility = Visibility.Collapsed;
            }
            else
            {
                BorderLaserPointerSettings.Visibility = Visibility.Visible;
                // Optionally hide other popups here
            }
        }

        /// <summary>
        /// Handles fade time selection from ComboBox.
        /// Index 0=3s, 1=5s, 2=10s, 3=15s, 4=30s, 5=1min, 6=2min, 7=3min, 8=5min
        /// </summary>
        private void ComboBoxLaserFadeTime_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ComboBoxLaserFadeTime == null) return;
            switch (ComboBoxLaserFadeTime.SelectedIndex)
            {
                case 0: laserFadeTimeMs = 3000; break;      // 3 seconds
                case 1: laserFadeTimeMs = 5000; break;      // 5 seconds
                case 2: laserFadeTimeMs = 10000; break;     // 10 seconds
                case 3: laserFadeTimeMs = 15000; break;     // 15 seconds
                case 4: laserFadeTimeMs = 30000; break;     // 30 seconds
                case 5: laserFadeTimeMs = 60000; break;     // 1 minute
                case 6: laserFadeTimeMs = 120000; break;    // 2 minutes
                case 7: laserFadeTimeMs = 180000; break;    // 3 minutes
                case 8: laserFadeTimeMs = 300000; break;    // 5 minutes
            }
        }

        /// <summary>Turns laser pointer mode ON.</summary>
        private void BtnLaserPointerOn_Click(object sender, RoutedEventArgs e)
        {
            isLaserPointerMode = true;
            TextBlockLaserStatus.Text = "Status: ON (" + GetLaserTimeLabel() + ")";
            TextBlockLaserStatus.Foreground = new SolidColorBrush(Colors.LimeGreen);
            BorderLaserPointer.Background = new SolidColorBrush(Color.FromArgb(60, 255, 0, 0));
            BorderLaserPointerSettings.Visibility = Visibility.Collapsed;
        }

        /// <summary>Turns laser pointer mode OFF.</summary>
        private void BtnLaserPointerOff_Click(object sender, RoutedEventArgs e)
        {
            isLaserPointerMode = false;
            TextBlockLaserStatus.Text = "Status: OFF";
            TextBlockLaserStatus.Foreground = new SolidColorBrush(Colors.Gray);
            BorderLaserPointer.Background = Brushes.Transparent;
            BorderLaserPointerSettings.Visibility = Visibility.Collapsed;
        }

        /// <summary>Returns a short label like "3s" or "2min".</summary>
        private string GetLaserTimeLabel()
        {
            if (laserFadeTimeMs < 60000) return (laserFadeTimeMs / 1000) + "s";
            return (laserFadeTimeMs / 60000) + "min";
        }

        // ─────────────────────────────────────────────────────────────────────
        // CORE LOGIC: SCHEDULE FADE + ANIMATION
        // ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Call this in your InkCanvas.StrokesChanged event handler when new strokes
        /// are added. If laser mode is ON, it schedules those strokes to fade out.
        /// </summary>
        /// <param name="newStrokes">The e.Added strokes from StrokesChanged event.</param>
        private void ScheduleLaserFade(StrokeCollection newStrokes)
        {
            if (!isLaserPointerMode || newStrokes == null || newStrokes.Count == 0) return;

            // Keep the real stroke references so they can be located in inkCanvas.Strokes later.
            // Also remember each stroke's starting alpha so the fade starts from the right place.
            var strokesToFade = new List<Stroke>();
            var originalAlphas = new List<byte>();
            foreach (Stroke s in newStrokes)
            {
                strokesToFade.Add(s);
                originalAlphas.Add(s.DrawingAttributes.Color.A);
            }

            // Start a timer — after the delay, begin the fade animation
            var timer = new System.Timers.Timer(laserFadeTimeMs);
            timer.AutoReset = false;
            timer.Elapsed += (s, ev) =>
            {
                // Must dispatch to UI thread for canvas manipulation
                Application.Current.Dispatcher.Invoke(() =>
                {
                    StartLaserFadeAnimation(strokesToFade, originalAlphas);
                });

                lock (laserTimers)
                {
                    laserTimers.Remove(timer);
                }
                timer.Dispose();
            };

            lock (laserTimers)
            {
                laserTimers.Add(timer);
            }
            timer.Start();
        }

        /// <summary>
        /// Fades the given strokes to fully transparent over LaserFadeAnimationMs
        /// milliseconds, then removes them from the canvas. All strokes in the batch
        /// fade together so the group disappears as one smooth motion.
        /// Uses ease-out curve for natural looking fade.
        /// </summary>
        private void StartLaserFadeAnimation(List<Stroke> strokes, List<byte> originalAlphas)
        {
            if (strokes == null || strokes.Count == 0) return;

            int totalFrames = Math.Max(1, LaserFadeAnimationMs / LaserFadeFrameMs);
            int frame = 0;

            var fadeTimer = new DispatcherTimer(DispatcherPriority.Render)
            {
                Interval = TimeSpan.FromMilliseconds(LaserFadeFrameMs)
            };

            fadeTimer.Tick += (s, e) =>
            {
                frame++;
                // Ease-out curve: fast at first, gentle at the end
                double progress = (double)frame / totalFrames;
                if (progress > 1.0) progress = 1.0;
                double eased = 1.0 - Math.Pow(1.0 - progress, 2);

                // Set flag so undo/redo system ignores these changes
                isLaserFadingInProgress = true;
                try
                {
                    for (int i = 0; i < strokes.Count; i++)
                    {
                        var stroke = strokes[i];
                        if (!inkCanvas.Strokes.Contains(stroke)) continue;

                        byte startAlpha = i < originalAlphas.Count ? originalAlphas[i] : (byte)255;
                        byte newAlpha = (byte)Math.Round(startAlpha * (1.0 - eased));

                        var color = stroke.DrawingAttributes.Color;
                        stroke.DrawingAttributes.Color = Color.FromArgb(
                            newAlpha, color.R, color.G, color.B);
                    }
                }
                catch { }
                finally
                {
                    isLaserFadingInProgress = false;
                }

                // Animation complete — remove strokes from canvas
                if (frame >= totalFrames)
                {
                    fadeTimer.Stop();

                    // Remove strokes without polluting the undo history.
                    // If you have an undo system, wrap removal in a "skip history" flag.
                    // Example with CommitReason pattern:
                    //   var previousCommitType = _currentCommitType;
                    //   _currentCommitType = CommitReason.CodeInput;
                    try
                    {
                        foreach (var stroke in strokes)
                        {
                            if (inkCanvas.Strokes.Contains(stroke))
                            {
                                inkCanvas.Strokes.Remove(stroke);
                            }
                        }
                    }
                    catch { }
                    // finally { _currentCommitType = previousCommitType; }
                }
            };

            fadeTimer.Start();
        }
    }
}

// ════════════════════════════════════════════════════════════════════════════════
// PART 2: XAML UI — Paste into your toolbar/floating bar in MainWindow.xaml
// ════════════════════════════════════════════════════════════════════════════════

/*
<!-- LASER POINTER BUTTON + SETTINGS POPUP -->
<!-- Put this inside your toolbar StackPanel/Grid -->

<Grid Margin="0,0,0,0" Width="24">
    <!-- The clickable laser button (circle icon with red dot) -->
    <Border Name="BorderLaserPointer" Background="Transparent" CornerRadius="3" 
            MouseUp="BorderLaserPointer_MouseUp" Cursor="Hand" ToolTip="Laser Pointer Mode">
        <Viewbox Margin="2">
            <Grid Width="20" Height="20">
                <!-- Outer circle -->
                <Ellipse Width="16" Height="16" 
                         Stroke="White" StrokeThickness="2" 
                         HorizontalAlignment="Center" VerticalAlignment="Center"/>
                <!-- Red center dot -->
                <Ellipse Width="6" Height="6" Fill="Red" 
                         HorizontalAlignment="Center" VerticalAlignment="Center"/>
            </Grid>
        </Viewbox>
    </Border>

    <!-- Settings popup (shown/hidden on button click) -->
    <Border x:Name="BorderLaserPointerSettings" 
            Visibility="Collapsed" 
            Background="White" 
            BorderBrush="#CCCCCC" BorderThickness="1"
            CornerRadius="8" 
            Margin="-90,-230,-90,30" 
            Padding="10">
        <StackPanel>
            <!-- Title -->
            <TextBlock Text="Laser Pointer - Fade Time" 
                       FontWeight="SemiBold" FontSize="13" Margin="0,0,0,8"/>

            <!-- Fade time dropdown -->
            <ComboBox Name="ComboBoxLaserFadeTime" Width="150" SelectedIndex="0" 
                      SelectionChanged="ComboBoxLaserFadeTime_SelectionChanged">
                <ComboBoxItem Content="3 Seconds"/>
                <ComboBoxItem Content="5 Seconds"/>
                <ComboBoxItem Content="10 Seconds"/>
                <ComboBoxItem Content="15 Seconds"/>
                <ComboBoxItem Content="30 Seconds"/>
                <ComboBoxItem Content="1 Minute"/>
                <ComboBoxItem Content="2 Minutes"/>
                <ComboBoxItem Content="3 Minutes"/>
                <ComboBoxItem Content="5 Minutes"/>
            </ComboBox>

            <!-- ON/OFF buttons -->
            <StackPanel Orientation="Horizontal" Margin="0,10,0,0">
                <Button Name="BtnLaserPointerOn" Content="ON" Width="65" 
                        Margin="0,0,5,0" Click="BtnLaserPointerOn_Click"/>
                <Button Name="BtnLaserPointerOff" Content="OFF" Width="65" 
                        Click="BtnLaserPointerOff_Click"/>
            </StackPanel>

            <!-- Status text -->
            <TextBlock Name="TextBlockLaserStatus" Text="Status: OFF" 
                       FontSize="11" Margin="0,6,0,0" Foreground="Gray"/>
        </StackPanel>
    </Border>
</Grid>
*/

// ════════════════════════════════════════════════════════════════════════════════
// PART 3: INTEGRATION GUIDE — How to wire it up in your project
// ════════════════════════════════════════════════════════════════════════════════

/*
STEP-BY-STEP INTEGRATION:
==========================

1. ADD FIELDS & METHODS (PART 1) to your MainWindow.xaml.cs
   - Make sure you have: private InkCanvas inkCanvas; (your InkCanvas control)

2. ADD XAML (PART 2) to your toolbar in MainWindow.xaml

3. HOOK INTO InkCanvas.StrokesChanged EVENT:
   In your window constructor or Loaded event:
   
       inkCanvas.Strokes.StrokesChanged += InkCanvas_StrokesChanged;
   
   In the handler:
   
       private void InkCanvas_StrokesChanged(object sender, StrokeCollectionChangedEventArgs e)
       {
           if (e.Added.Count > 0)
           {
               // Your existing undo/history logic here...
               
               // >>> ADD THIS LINE to enable laser fade <<<
               ScheduleLaserFade(e.Added);
           }
       }

4. (OPTIONAL) PROTECT UNDO/REDO HISTORY:
   If you have undo/redo, check the flag in your DrawingAttributesChanged handler:
   
       private void Stroke_DrawingAttributesChanged(object sender, PropertyDataChangedEventArgs e)
       {
           // Skip history tracking while laser strokes are fading
           if (isLaserFadingInProgress) return;
           
           // ... your normal history tracking code ...
       }

5. (OPTIONAL) SKIP EFFECT PENS IN LASER MODE:
   If you have special effect pens that shouldn't work during laser:
   
       if (isLaserPointerMode) return; // skip effect pen conversion


LOGIC FLOW:
============

  User draws stroke
       │
       ▼
  StrokesChanged fires (e.Added has new strokes)
       │
       ▼
  ScheduleLaserFade(e.Added)
       │
       ├── isLaserPointerMode == false? → return (do nothing)
       │
       ▼
  Start Timer (laserFadeTimeMs delay)
       │
       ▼ (after delay)
  StartLaserFadeAnimation()
       │
       ├── DispatcherTimer ticks at 60fps for 700ms
       ├── Each tick: reduce alpha of all strokes in batch
       ├── Uses ease-out curve (fast start, smooth end)
       │
       ▼ (animation complete)
  Remove strokes from inkCanvas.Strokes


CUSTOMIZATION TIPS:
====================

- Change LaserFadeAnimationMs (default 700) for faster/slower fade
- Change LaserFadeFrameMs (default 16) for smoother/lighter animation
- Change the ease curve in StartLaserFadeAnimation:
    double eased = 1.0 - Math.Pow(1.0 - progress, 2);  // ease-out quad
    // Other options:
    // double eased = progress;                          // linear
    // double eased = progress * progress;              // ease-in quad
    // double eased = Math.Sin(progress * Math.PI / 2); // ease-out sine

- To add a red "laser" color to strokes in laser mode, modify ScheduleLaserFade:
    foreach (Stroke s in newStrokes)
    {
        s.DrawingAttributes.Color = Colors.Red;  // force red like a laser
        ...
    }
*/
