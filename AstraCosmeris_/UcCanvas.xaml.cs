using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfButton = System.Windows.Controls.Button;
using MediaColor = System.Windows.Media.Color;
using WpfColorConverter = System.Windows.Media.ColorConverter;
using WpfCursors = System.Windows.Input.Cursors;
using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;
using WpfPoint = System.Windows.Point;
using WpfSize = System.Windows.Size;

namespace AstraCosmeris_
{
    public partial class UcCanvas : System.Windows.Controls.UserControl
    {
        private const double ArtboardSize = 9000;
        private const int ColorWheelSize = 220;
        private readonly DashboardWindow parentDash;
        private readonly string canvasFilePath = DataManager.GetDataFilePath("canvas.isf");
        private readonly List<StrokeCollection> undoStack = new();
        private readonly Stack<StrokeCollection> redoStack = new();
        private readonly List<string> secretToolSequence = new();
        private readonly string[] drawingToolCycle = { "Pen", "Marker", "Highlighter", "Pencil", "Calligraphy" };
        private bool isRestoringStrokes;
        private bool isManualStrokeInProgress;
        private bool manualStrokeChanged;
        private bool isPanning;
        private bool suppressZoomSlider;
        private bool suppressColorControls;
        private Stroke? activeStroke;
        private Polyline? activePreviewLine;
        private WpfPoint panStartPoint;
        private WpfPoint panStartOffset;
        private double selectedHue;
        private double selectedSaturation;
        private double selectedValue = 1;
        private MediaColor baseColor = Colors.Black;
        private string currentTool = "Pen";

        public UcCanvas(DashboardWindow parent)
        {
            InitializeComponent();
            parentDash = parent;

            Loaded += UcCanvas_Loaded;
            Unloaded += UcCanvas_Unloaded;
            LoadSavedStrokes();
            DrawCanvas.Strokes.StrokesChanged += Strokes_StrokesChanged;

            GenerateColorWheel();
            ApplyTool("Pen");
            SetBaseColor(Colors.Black);
            RecordUndoSnapshot();
        }

        private void LoadSavedStrokes()
        {
            if (!File.Exists(canvasFilePath))
                return;

            try
            {
                using FileStream stream = File.OpenRead(canvasFilePath);
                DrawCanvas.Strokes = new StrokeCollection(stream);
                RebuildStrokePreviewLayer();
            }
            catch
            {
                // Keep drawing available even if a previous save was interrupted.
                DrawCanvas.Strokes = new StrokeCollection();
            }
        }

        private void SaveCanvas()
        {
            try
            {
                string? directory = System.IO.Path.GetDirectoryName(canvasFilePath);
                if (!string.IsNullOrWhiteSpace(directory))
                    Directory.CreateDirectory(directory);

                string tempPath = canvasFilePath + ".tmp";
                using (FileStream stream = File.Create(tempPath))
                    DrawCanvas.Strokes.Save(stream);

                File.Move(tempPath, canvasFilePath, overwrite: true);
            }
            catch
            {
                // A transient persistence failure must not interrupt drawing.
            }
        }

        private void UcCanvas_Unloaded(object sender, RoutedEventArgs e)
        {
            if (isManualStrokeInProgress)
                FinishManualStroke();
            SaveCanvas();
        }

        private void UcCanvas_Loaded(object sender, RoutedEventArgs e)
        {
            CenterCanvas();
            RebuildStrokePreviewLayer();
            FadeInToolbox();
            Keyboard.Focus(this);
        }

        private void FadeInToolbox()
        {
            CanvasRoot.Opacity = 0;
            var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(280))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            CanvasRoot.BeginAnimation(OpacityProperty, fade);
        }

        private void GenerateColorWheel()
        {
            var pixels = new byte[ColorWheelSize * ColorWheelSize * 4];
            double radius = ColorWheelSize / 2.0;

            for (int y = 0; y < ColorWheelSize; y++)
            {
                for (int x = 0; x < ColorWheelSize; x++)
                {
                    double dx = x - radius;
                    double dy = y - radius;
                    double distance = Math.Sqrt(dx * dx + dy * dy);
                    int index = (y * ColorWheelSize + x) * 4;

                    if (distance > radius)
                    {
                        pixels[index + 3] = 0;
                        continue;
                    }

                    double hue = (Math.Atan2(dy, dx) * 180 / Math.PI + 360) % 360;
                    double saturation = Math.Clamp(distance / radius, 0, 1);
                    MediaColor color = FromHsv(hue, saturation, 1.0);

                    pixels[index] = color.B;
                    pixels[index + 1] = color.G;
                    pixels[index + 2] = color.R;
                    pixels[index + 3] = 255;
                }
            }

            var bitmap = BitmapSource.Create(ColorWheelSize, ColorWheelSize, 96, 96, PixelFormats.Bgra32, null, pixels, ColorWheelSize * 4);
            bitmap.Freeze();
            ColorWheelImage.Source = bitmap;
        }

        private static MediaColor FromHsv(double hue, double saturation, double value)
        {
            double c = value * saturation;
            double x = c * (1 - Math.Abs((hue / 60) % 2 - 1));
            double m = value - c;
            double r = 0, g = 0, b = 0;

            if (hue < 60) { r = c; g = x; }
            else if (hue < 120) { r = x; g = c; }
            else if (hue < 180) { g = c; b = x; }
            else if (hue < 240) { g = x; b = c; }
            else if (hue < 300) { r = x; b = c; }
            else { r = c; b = x; }

            return MediaColor.FromRgb(
                (byte)Math.Round((r + m) * 255),
                (byte)Math.Round((g + m) * 255),
                (byte)Math.Round((b + m) * 255));
        }

        private void ToolButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is WpfButton { Tag: string tool })
            {
                ApplyTool(tool);
                TrackSecretToolSequence(tool);
            }
        }

        private void Canvas_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            ModifierKeys modifiers = Keyboard.Modifiers;
            bool ctrl = modifiers.HasFlag(ModifierKeys.Control);
            bool shift = modifiers.HasFlag(ModifierKeys.Shift);
            bool alt = modifiers.HasFlag(ModifierKeys.Alt);

            if (IsTextInputFocused(e.OriginalSource))
                return;

            if (key == Key.F11 && !ctrl && !alt)
            {
                ToggleFullscreenFromShortcut();
                e.Handled = true;
                return;
            }

            if (ctrl)
            {
                switch (key)
                {
                    case Key.Z when shift:
                    case Key.Y:
                        RedoCanvas();
                        e.Handled = true;
                        return;
                    case Key.Z:
                        UndoCanvas();
                        e.Handled = true;
                        return;
                    case Key.S:
                        ExportCanvas();
                        e.Handled = true;
                        return;
                    case Key.D0:
                    case Key.NumPad0:
                        CenterCanvas(animated: true);
                        CanvasStatusText.Text = LanguageManager.TranslateLiteral("Canvas centered");
                        e.Handled = true;
                        return;
                }
            }

            if (alt || modifiers.HasFlag(ModifierKeys.Control))
                return;

            switch (key)
            {
                case Key.Tab:
                    ToggleSidebarFromShortcut();
                    e.Handled = true;
                    return;
                case Key.D1:
                case Key.NumPad1:
                case Key.P:
                    SwitchToolFromShortcut("Pen");
                    e.Handled = true;
                    return;
                case Key.D2:
                case Key.NumPad2:
                case Key.B:
                case Key.M:
                    SwitchToolFromShortcut("Marker");
                    e.Handled = true;
                    return;
                case Key.D3:
                case Key.NumPad3:
                case Key.L:
                    SwitchToolFromShortcut("Highlighter");
                    e.Handled = true;
                    return;
                case Key.D4:
                case Key.NumPad4:
                case Key.N:
                    SwitchToolFromShortcut("Pencil");
                    e.Handled = true;
                    return;
                case Key.D5:
                case Key.NumPad5:
                case Key.C:
                    SwitchToolFromShortcut("Calligraphy");
                    e.Handled = true;
                    return;
                case Key.D6:
                case Key.NumPad6:
                case Key.E:
                    SwitchToolFromShortcut("Eraser");
                    e.Handled = true;
                    return;
                case Key.D7:
                case Key.NumPad7:
                case Key.H:
                    SwitchToolFromShortcut("Hand");
                    e.Handled = true;
                    return;
                case Key.D8:
                case Key.NumPad8:
                case Key.V:
                    SwitchToolFromShortcut("Select");
                    e.Handled = true;
                    return;
                case Key.OemOpenBrackets:
                    CycleDrawingTool(-1);
                    e.Handled = true;
                    return;
                case Key.OemCloseBrackets:
                    CycleDrawingTool(1);
                    e.Handled = true;
                    return;
            }
        }

        private static bool IsTextInputFocused(object originalSource)
        {
            DependencyObject? current = Keyboard.FocusedElement as DependencyObject ?? originalSource as DependencyObject;
            while (current != null)
            {
                if (current is System.Windows.Controls.Primitives.TextBoxBase ||
                    current is PasswordBox)
                    return true;

                current = GetInputParent(current);
            }

            return false;
        }

        private static DependencyObject? GetInputParent(DependencyObject source)
        {
            try
            {
                DependencyObject? parent = VisualTreeHelper.GetParent(source);
                if (parent != null)
                    return parent;
            }
            catch (InvalidOperationException)
            {
            }

            return LogicalTreeHelper.GetParent(source);
        }

        private void SwitchToolFromShortcut(string tool)
        {
            ApplyTool(tool);
            CanvasStatusText.Text = $"{CanvasStatusText.Text} · shortcut";
        }

        private void CycleDrawingTool(int direction)
        {
            int currentIndex = Array.IndexOf(drawingToolCycle, currentTool);
            if (currentIndex < 0)
                currentIndex = 0;

            int nextIndex = (currentIndex + direction + drawingToolCycle.Length) % drawingToolCycle.Length;
            SwitchToolFromShortcut(drawingToolCycle[nextIndex]);
        }

        private void ApplyTool(string tool)
        {
            currentTool = tool;
            UpdateToolOptionAvailability();

            switch (tool)
            {
                case "Eraser":
                    DrawCanvas.EditingMode = InkCanvasEditingMode.None;
                    DrawCanvas.Cursor = WpfCursors.Cross;
                    CanvasStatusText.Text = LanguageManager.TranslateLiteral("Eraser ready");
                    break;
                case "Hand":
                    DrawCanvas.EditingMode = InkCanvasEditingMode.None;
                    DrawCanvas.Cursor = WpfCursors.SizeAll;
                    CanvasStatusText.Text = LanguageManager.TranslateLiteral("Hand mode: drag the paper");
                    break;
                case "Select":
                    DrawCanvas.EditingMode = InkCanvasEditingMode.None;
                    DrawCanvas.Cursor = WpfCursors.Arrow;
                    CanvasStatusText.Text = LanguageManager.TranslateLiteral("Select mode");
                    break;
                default:
                    DrawCanvas.EditingMode = InkCanvasEditingMode.None;
                    DrawCanvas.Cursor = WpfCursors.Pen;
                    ApplyBrushPreset(tool);
                    CanvasStatusText.Text = $"{tool} ready";
                    break;
            }
        }

        private void UpdateToolOptionAvailability()
        {
            bool drawingToolSelected = drawingToolCycle.Contains(currentTool, StringComparer.OrdinalIgnoreCase);
            SetBrushOptionState(BrushSizeLabel, drawingToolSelected);
            SetBrushOptionState(SizeSlider, drawingToolSelected);
            SetBrushOptionState(BrushOpacityLabel, drawingToolSelected);
            SetBrushOptionState(OpacitySlider, drawingToolSelected);
            SetBrushOptionState(BrushBrightnessLabel, drawingToolSelected);
            SetBrushOptionState(BrightnessSlider, drawingToolSelected);
            SetBrushOptionState(ColorPickerPanel, drawingToolSelected);
            SetBrushOptionState(ColorCodePanel, drawingToolSelected);
            SetBrushOptionState(ColorSwatchesPanel, drawingToolSelected);
        }

        private static void SetBrushOptionState(FrameworkElement element, bool isEnabled)
        {
            element.IsEnabled = isEnabled;
            element.Opacity = isEnabled ? 1 : 0.35;
        }

        private void ApplyBrushPreset(string tool)
        {
            DrawingAttributes attributes = new()
            {
                Color = ComposeBrushColor(),
                FitToCurve = true,
                IgnorePressure = false,
                StylusTip = StylusTip.Ellipse
            };

            double size = SizeSlider.Value;
            switch (tool)
            {
                case "Marker":
                    attributes.Width = Math.Max(8, size * 1.8);
                    attributes.Height = Math.Max(8, size * 1.8);
                    break;
                case "Highlighter":
                    attributes.Color = MediaColor.FromArgb((byte)Math.Round(120 * OpacitySlider.Value), baseColor.R, baseColor.G, baseColor.B);
                    attributes.Width = Math.Max(16, size * 3);
                    attributes.Height = Math.Max(10, size * 1.8);
                    attributes.StylusTip = StylusTip.Rectangle;
                    break;
                case "Pencil":
                    attributes.Width = Math.Max(1, size * 0.55);
                    attributes.Height = Math.Max(1, size * 0.55);
                    break;
                case "Calligraphy":
                    attributes.Width = Math.Max(3, size * 2.2);
                    attributes.Height = Math.Max(1, size * 0.8);
                    attributes.StylusTip = StylusTip.Rectangle;
                    break;
                default:
                    attributes.Width = size;
                    attributes.Height = size;
                    break;
            }

            DrawCanvas.DefaultDrawingAttributes = attributes;
        }

        private MediaColor ComposeBrushColor()
        {
            return MediaColor.FromArgb((byte)Math.Round(OpacitySlider.Value * 255), baseColor.R, baseColor.G, baseColor.B);
        }

        private void SizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (DrawCanvas == null || CanvasStatusText == null) return;
            if (currentTool is not ("Eraser" or "Hand" or "Select")) ApplyBrushPreset(currentTool);
            CanvasStatusText.Text = $"Brush size {Math.Round(SizeSlider.Value)} px";
        }

        private void OpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (DrawCanvas == null) return;
            if (currentTool is not ("Eraser" or "Hand" or "Select")) ApplyBrushPreset(currentTool);
            UpdateColorPreview();
        }

        private void ZoomSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (ZoomTransform == null || suppressZoomSlider) return;
            SetZoom(ZoomSlider.Value, new WpfPoint(CanvasViewport.ActualWidth / 2, CanvasViewport.ActualHeight / 2));
        }

        private void ColorWheel_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            ColorWheelImage.CaptureMouse();
            PickWheelColor(e.GetPosition(ColorWheelImage));
        }

        private void ColorWheel_MouseMove(object sender, WpfMouseEventArgs e)
        {
            if (Mouse.LeftButton == MouseButtonState.Pressed && ColorWheelImage.IsMouseCaptured)
                PickWheelColor(e.GetPosition(ColorWheelImage));
            else if (Mouse.LeftButton == MouseButtonState.Released && ColorWheelImage.IsMouseCaptured)
                ColorWheelImage.ReleaseMouseCapture();
        }

        private void ColorWheel_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (ColorWheelImage.IsMouseCaptured)
                ColorWheelImage.ReleaseMouseCapture();
        }

        private void PickWheelColor(WpfPoint point)
        {
            double radius = ColorWheelImage.ActualWidth / 2.0;
            double dx = point.X - radius;
            double dy = point.Y - radius;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            if (distance > radius) return;

            selectedHue = (Math.Atan2(dy, dx) * 180 / Math.PI + 360) % 360;
            selectedSaturation = Math.Clamp(distance / radius, 0, 1);
            ApplyHsvColor();
        }

        private void BrightnessSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (BrightnessSlider == null || suppressColorControls) return;
            selectedValue = Math.Clamp(BrightnessSlider.Value, 0, 1);
            ApplyHsvColor();
        }

        private void ApplyHsvColor()
        {
            SetBaseColor(FromHsv(selectedHue, selectedSaturation, selectedValue), updateHsvState: false);
        }

        private void Swatch_Click(object sender, RoutedEventArgs e)
        {
            if (sender is WpfButton { Tag: string hex })
                SetBaseColor((MediaColor)WpfColorConverter.ConvertFromString(hex));
        }

        private void SetBaseColor(MediaColor color, bool updateHsvState = true)
        {
            baseColor = color;
            if (updateHsvState)
                UpdateHsvStateFromColor(color);

            if (currentTool is not ("Eraser" or "Hand" or "Select")) ApplyBrushPreset(currentTool);
            UpdateColorPreview();
        }

        private void UpdateColorPreview()
        {
            if (CurrentColorPreview == null) return;
            MediaColor composed = ComposeBrushColor();
            CurrentColorPreview.Background = new SolidColorBrush(composed);
            CurrentColorText.Text = $"#{baseColor.R:X2}{baseColor.G:X2}{baseColor.B:X2}";

            if (ColorCodeInput != null && !ColorCodeInput.IsKeyboardFocused)
                ColorCodeInput.Text = CurrentColorText.Text;
        }

        private void UpdateHsvStateFromColor(MediaColor color)
        {
            double r = color.R / 255.0;
            double g = color.G / 255.0;
            double b = color.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b));
            double min = Math.Min(r, Math.Min(g, b));
            double delta = max - min;

            selectedValue = max;
            selectedSaturation = max <= 0 ? 0 : delta / max;

            if (delta <= 0)
                selectedHue = 0;
            else if (Math.Abs(max - r) < 0.0001)
                selectedHue = 60 * (((g - b) / delta) % 6);
            else if (Math.Abs(max - g) < 0.0001)
                selectedHue = 60 * (((b - r) / delta) + 2);
            else
                selectedHue = 60 * (((r - g) / delta) + 4);

            if (selectedHue < 0) selectedHue += 360;

            if (BrightnessSlider != null)
            {
                suppressColorControls = true;
                BrightnessSlider.Value = selectedValue;
                suppressColorControls = false;
            }
        }

        private void ColorCodeApply_Click(object sender, RoutedEventArgs e) => ApplyManualColorInput();

        private void ColorCodeInput_LostFocus(object sender, RoutedEventArgs e) => ApplyManualColorInput(showError: false);

        private void ColorCodeInput_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            ApplyManualColorInput();
            DrawCanvas.Focus();
        }

        private void ApplyManualColorInput(bool showError = true)
        {
            if (ColorCodeInput == null) return;

            if (TryParseManualColor(ColorCodeInput.Text, out MediaColor color))
            {
                SetBaseColor(color);
                CanvasStatusText.Text = $"Color {CurrentColorText.Text}";
                return;
            }

            if (showError)
                CanvasStatusText.Text = "Use #RRGGBB, #RGB, or RGB like 34, 80, 160.";
        }

        private static bool TryParseManualColor(string input, out MediaColor color)
        {
            color = Colors.Black;
            string text = input.Trim();
            if (string.IsNullOrWhiteSpace(text)) return false;

            if (text.StartsWith("rgb", StringComparison.OrdinalIgnoreCase))
            {
                int open = text.IndexOf('(');
                int close = text.LastIndexOf(')');
                if (open >= 0 && close > open)
                    text = text.Substring(open + 1, close - open - 1);
            }

            char[] separators = { ',', ';', ' ' };
            string[] parts = text.Split(separators, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 3 &&
                byte.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out byte r) &&
                byte.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out byte g) &&
                byte.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out byte b))
            {
                color = MediaColor.FromRgb(r, g, b);
                return true;
            }

            if (text.Length == 4 && text[0] == '#')
                text = $"#{text[1]}{text[1]}{text[2]}{text[2]}{text[3]}{text[3]}";

            try
            {
                object converted = WpfColorConverter.ConvertFromString(text);
                if (converted is MediaColor parsed)
                {
                    color = MediaColor.FromRgb(parsed.R, parsed.G, parsed.B);
                    return true;
                }
            }
            catch
            {
                return false;
            }

            return false;
        }

        private void CanvasViewport_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            double zoomFactor = e.Delta > 0 ? 1.12 : 0.89;
            SetZoom(Math.Clamp(ZoomTransform.ScaleX * zoomFactor, ZoomSlider.Minimum, ZoomSlider.Maximum), e.GetPosition(CanvasViewport));
            e.Handled = true;
        }

        private void SetZoom(double newZoom, WpfPoint viewportPoint)
        {
            double oldZoom = ZoomTransform.ScaleX;
            if (Math.Abs(oldZoom - newZoom) < 0.001) return;

            double worldX = (viewportPoint.X - PanTransform.X) / oldZoom;
            double worldY = (viewportPoint.Y - PanTransform.Y) / oldZoom;

            ZoomTransform.ScaleX = newZoom;
            ZoomTransform.ScaleY = newZoom;
            PanTransform.X = viewportPoint.X - worldX * newZoom;
            PanTransform.Y = viewportPoint.Y - worldY * newZoom;

            suppressZoomSlider = true;
            ZoomSlider.Value = newZoom;
            suppressZoomSlider = false;
            if (CanvasStatusText != null)
                CanvasStatusText.Text = $"Zoom {Math.Round(newZoom * 100)}%";
            RebuildStrokePreviewLayer();
        }

        private void CanvasViewport_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (currentTool == "Select") return;

            if (currentTool != "Hand" && !Keyboard.IsKeyDown(Key.Space))
            {
                StartManualStroke(e.GetPosition(CanvasViewport));
                CanvasViewport.CaptureMouse();
                e.Handled = true;
                return;
            }

            isPanning = true;
            panStartPoint = e.GetPosition(CanvasViewport);
            panStartOffset = new WpfPoint(PanTransform.X, PanTransform.Y);
            CanvasViewport.CaptureMouse();
            e.Handled = true;
        }

        private void CanvasViewport_PreviewMouseMove(object sender, WpfMouseEventArgs e)
        {
            if (isManualStrokeInProgress)
            {
                ContinueManualStroke(e.GetPosition(CanvasViewport));
                e.Handled = true;
                return;
            }

            if (!isPanning) return;

            WpfPoint current = e.GetPosition(CanvasViewport);
            PanTransform.X = panStartOffset.X + current.X - panStartPoint.X;
            PanTransform.Y = panStartOffset.Y + current.Y - panStartPoint.Y;
            RebuildStrokePreviewLayer();
            e.Handled = true;
        }

        private void CanvasViewport_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (isManualStrokeInProgress)
            {
                FinishManualStroke();
                e.Handled = true;
                return;
            }

            if (!isPanning) return;

            isPanning = false;
            CanvasViewport.ReleaseMouseCapture();
            e.Handled = true;
        }

        private void StartManualStroke(WpfPoint viewportPoint)
        {
            DrawCanvas.Focus();
            manualStrokeChanged = false;

            if (currentTool == "Eraser")
            {
                isManualStrokeInProgress = true;
                EraseAt(viewportPoint);
                return;
            }

            WpfPoint worldPoint = ViewportToWorld(viewportPoint);
            var points = new StylusPointCollection { new StylusPoint(worldPoint.X, worldPoint.Y) };
            activeStroke = new Stroke(points, DrawCanvas.DefaultDrawingAttributes.Clone());
            activePreviewLine = CreatePreviewLine(activeStroke);

            isManualStrokeInProgress = true;
            DrawCanvas.Strokes.Add(activeStroke);
            StrokePreviewLayer.Children.Add(activePreviewLine);
            manualStrokeChanged = true;
        }

        private void ContinueManualStroke(WpfPoint viewportPoint)
        {
            if (Mouse.LeftButton != MouseButtonState.Pressed)
                return;

            if (currentTool == "Eraser")
            {
                EraseAt(viewportPoint);
                return;
            }

            if (activeStroke == null)
                return;

            WpfPoint worldPoint = ViewportToWorld(viewportPoint);
            activeStroke.StylusPoints.Add(new StylusPoint(worldPoint.X, worldPoint.Y));
            activePreviewLine?.Points.Add(viewportPoint);
            manualStrokeChanged = true;
        }

        private void FinishManualStroke()
        {
            if (!isManualStrokeInProgress && activeStroke == null)
                return;

            bool shouldRecordSnapshot = manualStrokeChanged;
            activeStroke = null;
            activePreviewLine = null;
            isManualStrokeInProgress = false;
            manualStrokeChanged = false;

            if (CanvasViewport.IsMouseCaptured)
                CanvasViewport.ReleaseMouseCapture();

            if (shouldRecordSnapshot)
            {
                RecordUndoSnapshot();
                redoStack.Clear();
                SaveCanvas();
            }
        }

        private WpfPoint ViewportToWorld(WpfPoint point)
        {
            double zoom = Math.Max(0.001, ZoomTransform.ScaleX);
            return new WpfPoint((point.X - PanTransform.X) / zoom, (point.Y - PanTransform.Y) / zoom);
        }

        private WpfPoint WorldToViewport(WpfPoint point)
        {
            double zoom = ZoomTransform.ScaleX;
            return new WpfPoint(point.X * zoom + PanTransform.X, point.Y * zoom + PanTransform.Y);
        }

        private void EraseAt(WpfPoint viewportPoint)
        {
            WpfPoint worldPoint = ViewportToWorld(viewportPoint);
            double radius = 12 / Math.Max(0.001, ZoomTransform.ScaleX);
            var hits = DrawCanvas.Strokes.Where(stroke => stroke.HitTest(worldPoint, radius)).ToList();
            if (hits.Count == 0) return;

            foreach (Stroke stroke in hits)
                DrawCanvas.Strokes.Remove(stroke);

            RebuildStrokePreviewLayer();
            manualStrokeChanged = true;
        }

        private void RebuildStrokePreviewLayer()
        {
            if (StrokePreviewLayer == null || DrawCanvas == null) return;

            StrokePreviewLayer.Children.Clear();
            foreach (Stroke stroke in DrawCanvas.Strokes)
                StrokePreviewLayer.Children.Add(CreatePreviewLine(stroke));
        }

        private Polyline CreatePreviewLine(Stroke stroke)
        {
            DrawingAttributes attributes = stroke.DrawingAttributes;
            var line = new Polyline
            {
                Stroke = new SolidColorBrush(attributes.Color),
                StrokeThickness = Math.Max(1, Math.Max(attributes.Width, attributes.Height) * ZoomTransform.ScaleX),
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                IsHitTestVisible = false
            };

            foreach (StylusPoint point in stroke.StylusPoints)
                line.Points.Add(WorldToViewport(new WpfPoint(point.X, point.Y)));

            return line;
        }

        private void BtnUndo_Click(object sender, RoutedEventArgs e)
        {
            UndoCanvas();
        }

        private void UndoCanvas()
        {
            if (undoStack.Count <= 1) return;

            redoStack.Push(DrawCanvas.Strokes.Clone());
            undoStack.RemoveAt(undoStack.Count - 1);
            RestoreStrokes(undoStack.Last());
            SaveCanvas();
            CanvasStatusText.Text = LanguageManager.TranslateLiteral("Undo");
        }

        private void BtnRedo_Click(object sender, RoutedEventArgs e)
        {
            RedoCanvas();
        }

        private void RedoCanvas()
        {
            if (redoStack.Count == 0) return;

            StrokeCollection strokes = redoStack.Pop();
            RestoreStrokes(strokes);
            undoStack.Add(strokes.Clone());
            SaveCanvas();
            CanvasStatusText.Text = LanguageManager.TranslateLiteral("Redo");
        }

        private void Strokes_StrokesChanged(object? sender, StrokeCollectionChangedEventArgs e)
        {
            if (isRestoringStrokes) return;
            if (isManualStrokeInProgress) return;
            RebuildStrokePreviewLayer();
            RecordUndoSnapshot();
            redoStack.Clear();
            SaveCanvas();
        }

        private void RecordUndoSnapshot()
        {
            undoStack.Add(DrawCanvas.Strokes.Clone());
            if (undoStack.Count > 60)
                undoStack.RemoveAt(0);
        }

        private void RestoreStrokes(StrokeCollection strokes)
        {
            isRestoringStrokes = true;
            DrawCanvas.Strokes = strokes.Clone();
            DrawCanvas.Strokes.StrokesChanged += Strokes_StrokesChanged;
            RebuildStrokePreviewLayer();
            isRestoringStrokes = false;
        }

        private void BtnCenter_Click(object sender, RoutedEventArgs e)
        {
            CenterCanvas(animated: true);
        }

        private void CenterCanvas(bool animated = false)
        {
            if (CanvasViewport.ActualWidth <= 0 || CanvasViewport.ActualHeight <= 0) return;

            double targetX = (CanvasViewport.ActualWidth - ArtboardSize * ZoomTransform.ScaleX) / 2;
            double targetY = (CanvasViewport.ActualHeight - ArtboardSize * ZoomTransform.ScaleY) / 2;

            if (!animated)
            {
                PanTransform.X = targetX;
                PanTransform.Y = targetY;
                return;
            }

            AnimatePan(targetX, targetY);
        }

        private void AnimatePan(double x, double y)
        {
            var easing = new CubicEase { EasingMode = EasingMode.EaseOut };
            PanTransform.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(x, TimeSpan.FromMilliseconds(260)) { EasingFunction = easing });
            PanTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(y, TimeSpan.FromMilliseconds(260)) { EasingFunction = easing });
        }

        private void BtnSettings_Click(object sender, RoutedEventArgs e)
        {
            BtnSettings.ContextMenu.IsOpen = true;
        }

        private void MenuToggleSidebar_Click(object sender, RoutedEventArgs e) => ToggleSidebarFromShortcut();
        private void MenuFullScreen_Click(object sender, RoutedEventArgs e) => ToggleFullscreenFromShortcut();

        private void ToggleSidebarFromShortcut()
        {
            parentDash?.ToggleSidebar();
            CanvasStatusText.Text = LanguageManager.TranslateLiteral("Sidebar toggled");
            Focus();
        }

        private void ToggleFullscreenFromShortcut()
        {
            parentDash?.ToggleFullScreen();
            CanvasStatusText.Text = LanguageManager.TranslateLiteral("Fullscreen toggled");
            Focus();
        }

        private void MenuClear_Click(object sender, RoutedEventArgs e)
        {
            if (DrawCanvas.Strokes.Count == 0) return;
            if (!AstraDialogWindow.Confirm(
                    LanguageManager.TranslateLiteral("Clear canvas?"),
                    LanguageManager.TranslateLiteral("Clear every current stroke? This part cannot be undone after Astra closes."),
                    LanguageManager.TranslateLiteral("Clear"),
                    LanguageManager.TranslateLiteral("Keep")))
                return;

            DrawCanvas.Strokes.Clear();
            RebuildStrokePreviewLayer();
            SaveCanvas();
            CanvasStatusText.Text = LanguageManager.TranslateLiteral("Canvas cleared");
        }

        private void MenuExport_Click(object sender, RoutedEventArgs e)
        {
            ExportCanvas();
        }

        private void ExportCanvas()
        {
            Rect bounds = DrawCanvas.Strokes.GetBounds();
            if (bounds.IsEmpty)
            {
                AstraDialogWindow.ShowMessage(
                    LanguageManager.TranslateLiteral("Canvas is empty"),
                    LanguageManager.TranslateLiteral("There are no strokes to export as PNG."));
                return;
            }

            const double padding = 32;
            int width = Math.Max(1, (int)Math.Ceiling(bounds.Width + padding * 2));
            int height = Math.Max(1, (int)Math.Ceiling(bounds.Height + padding * 2));

            StrokeCollection exportStrokes = DrawCanvas.Strokes.Clone();
            Matrix offset = new(1, 0, 0, 1, -bounds.Left + padding, -bounds.Top + padding);
            exportStrokes.Transform(offset, false);

            var exportCanvas = new InkCanvas
            {
                Width = width,
                Height = height,
                Background = WpfBrushes.White,
                Strokes = exportStrokes
            };
            exportCanvas.Measure(new WpfSize(width, height));
            exportCanvas.Arrange(new Rect(0, 0, width, height));
            exportCanvas.UpdateLayout();

            RenderTargetBitmap rtb = new(width, height, 96d, 96d, PixelFormats.Pbgra32);
            rtb.Render(exportCanvas);

            BitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb));

            Microsoft.Win32.SaveFileDialog dlg = new()
            {
                DefaultExt = ".png",
                Filter = "PNG Image|*.png",
                FileName = "AstraCanvas.png"
            };

            if (dlg.ShowDialog() == true)
            {
                using var fs = File.OpenWrite(dlg.FileName);
                encoder.Save(fs);
                AstraDialogWindow.ShowMessage(
                    LanguageManager.TranslateLiteral("PNG exported"),
                    LanguageManager.TranslateLiteral("The drawing was saved."));
            }
        }

        private void TrackSecretToolSequence(string tool)
        {
            secretToolSequence.Add(tool);
            if (secretToolSequence.Count > 5)
                secretToolSequence.RemoveAt(0);

            string pattern = string.Join(",", secretToolSequence);
            if (pattern != "Pen,Eraser,Hand,Highlighter,Pen") return;

            SetBaseColor((MediaColor)WpfColorConverter.ConvertFromString("#FF79C6"));
            SizeSlider.Value = 9;
            OpacitySlider.Value = 0.82;
            ApplyTool("Marker");
            CanvasStatusText.Text = LanguageManager.TranslateLiteral("Moon Prism palette unlocked.");
            secretToolSequence.Clear();
        }
    }
}
