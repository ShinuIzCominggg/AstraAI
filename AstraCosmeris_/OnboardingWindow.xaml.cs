using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using WpfButton = System.Windows.Controls.Button;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfColor = System.Windows.Media.Color;
using WpfFontFamily = System.Windows.Media.FontFamily;
using WpfKeyEventArgs = System.Windows.Input.KeyEventArgs;
using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;
using WpfPasswordBox = System.Windows.Controls.PasswordBox;
using WpfPoint = System.Windows.Point;
using WpfTextBox = System.Windows.Controls.TextBox;

namespace AstraCosmeris_
{
    public partial class OnboardingWindow : Window
    {
        private static readonly string[] Providers =
        {
            "Groq", "OpenAI", "Gemini", "Claude", "OpenRouter", "Mistral", "DeepSeek", "xAI"
        };

        private readonly bool previewMode;
        private CancellationTokenSource? typingCancellation;
        private string pendingLanguageCode;
        private bool? configureAi;
        private List<AstraModelPreset> currentModelPresets = new();
        private bool isTyping;
        private bool isLoaded;
        private int pageIndex;
        private string fullTitle = "";
        private string fullBody = "";
        private WpfFontFamily starbornFont = AstraFontManager.DisplayFont;

        public OnboardingWindow(bool previewMode = false)
        {
            this.previewMode = previewMode;
            pendingLanguageCode = NormalizeOnboardingLanguage(DataManager.Data.UiConfig.LanguageCode);

            InitializeComponent();
            ApplyStarbornFont();
            InitializeFields();
            UpdateNamePlaceholder();
        }

        private void InitializeFields()
        {
            TxtUserName.Text = DataManager.Data.LocalUserName;
            CboProvider.ItemsSource = Providers;

            string provider = DataManager.NormalizeProviderName(DataManager.Data.ApiProvider);
            CboProvider.SelectedItem = Providers.FirstOrDefault(item => item.Equals(provider, StringComparison.OrdinalIgnoreCase))
                ?? Providers[0];
            UpdateModelChoices();
        }

        private void ApplyStarbornFont()
        {
            starbornFont = AstraFontManager.DisplayFont;
            BrandAstra.FontFamily = starbornFont;
            BrandCosmeris.FontFamily = starbornFont;
            SpeechTitle.FontFamily = starbornFont;
            AiFieldsTitle.FontFamily = starbornFont;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            isLoaded = true;
            FitToWorkingArea();
            StartDecorativeAnimations();
            PopInitialComponents();
            RenderPage();
        }

        private void FitToWorkingArea()
        {
            Rect workArea = MonitorWorkAreaHelper.GetWorkArea(this);
            double scale = Math.Min(1.0, Math.Min((workArea.Width - 24) / 950.0, (workArea.Height - 24) / 630.0));
            Width = Math.Max(640, 950 * scale);
            Height = Math.Max(424, 630 * scale);
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
                DragMove();
        }

        private void Window_PreviewKeyDown(object sender, WpfKeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                BtnClose_Click(this, new RoutedEventArgs());
                e.Handled = true;
                return;
            }

            if (pageIndex is 1 or 7)
                return;

            if (e.Key is Key.Enter or Key.Space && Keyboard.FocusedElement is not WpfTextBox && Keyboard.FocusedElement is not WpfPasswordBox)
            {
                AstraNextButton_Click(AstraNextButton, new RoutedEventArgs());
                e.Handled = true;
            }
        }

        private void RenderPage()
        {
            if (!isLoaded)
                return;

            CancelTyping();
            OnboardingPage page = GetPage(pageIndex);
            fullTitle = Localized(page.TitleKey, page.TitleFallback);
            fullBody = Localized(page.BodyKey, page.BodyFallback);
            SpeechTitle.FontFamily = pageIndex != 3
                ? starbornFont
                : new WpfFontFamily("Segoe UI");
            SpeechTitle.FontWeight = pageIndex != 3
                ? FontWeights.Normal
                : FontWeights.Bold;
            AiFieldsTitle.FontFamily = SpeechTitle.FontFamily;
            AiFieldsTitle.FontWeight = SpeechTitle.FontWeight;
            SpeechBody.FontFamily = pageIndex == 0
                ? starbornFont
                : new WpfFontFamily("Segoe UI");
            SpeechBody.FontWeight = FontWeights.Normal;

            SpeechTitle.FontSize = page.TitleSize;
            SpeechBody.FontSize = page.BodySize;
            SpeechBody.LineHeight = page.BodySize + 9;
            SpeechBody.VerticalAlignment = pageIndex == 0 ? VerticalAlignment.Top : VerticalAlignment.Center;
            ApplyPageLayout(pageIndex);

            bool showSpeech = pageIndex != 9;
            SpeechBubblePanel.Visibility = showSpeech ? Visibility.Visible : Visibility.Collapsed;
            LanguageChoicesPanel.Visibility = pageIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
            NamePanel.Visibility = pageIndex == 6 ? Visibility.Visible : Visibility.Collapsed;
            AiChoicePanel.Visibility = pageIndex == 7 ? Visibility.Visible : Visibility.Collapsed;
            AiFieldsPanel.Visibility = pageIndex == 9 ? Visibility.Visible : Visibility.Collapsed;
            MemoryDecoration.Visibility = Visibility.Visible;
            bool isChoicePage = pageIndex is 1 or 7;
            ClickAstraArcCanvas.Visibility = isChoicePage ? Visibility.Collapsed : Visibility.Visible;
            AstraNextButton.IsEnabled = !isChoicePage;

            BrandAstra.Text = "Astra";
            BrandCosmeris.Text = "Cosmeris";
            RenderCurvedClickLabel(Localized("onboarding.presentation.click_astra", "Click on Astra to continue"));
            BtnClose.ToolTip = Localized("onboarding.close", "Close onboarding");
            BtnEnglish.Content = pendingLanguageCode == "en" ? "ENGLISH" : "TIẾNG ANH";
            BtnVietnamese.Content = pendingLanguageCode == "en" ? "VIETNAMESE" : "TIẾNG VIỆT";
            BtnAiYes.Content = Localized("onboarding.choice.yes", "Yes");
            BtnAiLater.Content = Localized("onboarding.choice.later", "Later");
            BtnEnglish.FontFamily = starbornFont;
            BtnVietnamese.FontFamily = starbornFont;
            BtnAiYes.FontFamily = starbornFont;
            BtnAiLater.FontFamily = starbornFont;
            TxtNamePlaceholder.Text = Localized("onboarding.name.placeholder", "Enter your name");

            AiFieldsTitle.Text = "";
            LblProvider.Text = Localized("onboarding.ai.provider", "Provider");
            LblModel.Text = Localized("onboarding.ai.model", "Model");
            LblApiKey.Text = Localized("onboarding.ai.api_key", "API key");
            TxtApiPlaceholder.Text = Localized("onboarding.ai.api_placeholder", "Paste an API key, or leave this empty for later");
            TxtApiKey.ToolTip = TxtApiPlaceholder.Text;
            UpdateApiPlaceholder();

            UpdateChoiceVisuals();
            PopPageComponents();

            if (pageIndex == 9)
                _ = TypeAiFieldsTitleAsync(fullTitle);
            else
                _ = TypeConversationAsync(fullTitle, fullBody);
        }

        private OnboardingPage GetPage(int index)
        {
            return index switch
            {
                0 => new("onboarding.presentation.page.1.title", "Hii", "onboarding.presentation.page.1.body", "IT'S ASTRA HERE,\nYOUR NEW FRIEND!", 38, 27),
                1 => new("onboarding.presentation.page.2.title", "First of all,", "onboarding.presentation.page.2.body", "May I ask you about the\nlanguage we can use to\ncommunicate?", 31, 29),
                2 => new("onboarding.presentation.page.3.title", "Got it!", "onboarding.presentation.page.3.body", "It is really really\nlucky as we share\nthe same language!", 34, 28),
                3 => new("onboarding.presentation.page.4.title", "Let's me introduce myself!", "onboarding.presentation.page.4.body", "I am Astra Cosmeris.\nI was born beyond the stars; you\nmay simply refer to me as Astra.", 27, 27),
                4 => new("onboarding.presentation.page.5.title", "", "onboarding.presentation.page.5.body", "Astra can do things for you.\nI can talk, I can memorize, I can\ntrack your plan, and announce the\nimportant things in life.", 1, 27),
                5 => new("onboarding.presentation.page.6.title", "", "onboarding.presentation.page.6.body", "Even though I am not flawless,\nI can change in the way you like.\nThe more I talk to you, the more\nthings I learn from you.\nPlease guide me; I will also\naccompany you through life.", 1, 25),
                6 => new("onboarding.presentation.page.7.title", "", "onboarding.presentation.page.7.body", "I think that is enough for me.\nWe will learn about each other later.\nI still don't know your name yet.\nHow may I call you?", 1, 25),
                7 => new("onboarding.presentation.page.8.title", "", "onboarding.presentation.page.8.body", "Would you like to\nconfigure my ‘core’? It is a\nstar that lives inside me. How I\nthink and answer depends on it.", 1, 25),
                8 when configureAi == false => new("onboarding.presentation.page.9.later.title", "", "onboarding.presentation.page.9.later.body", "No worries. We can configure it\nlater in Astra Settings.", 1, 27),
                8 => new("onboarding.presentation.page.9.yes.title", "", "onboarding.presentation.page.9.yes.body", "Yes, thank you so much!\nLet me guide you through\nthe config.", 1, 28),
                9 => new("onboarding.presentation.page.10.title", "", "", "", 1, 20),
                _ => new("onboarding.presentation.page.11.title", "", "onboarding.presentation.page.11.body", "Alright, our initial agreement\nis perfectly completed. Shall we\nstep into our journey together?", 1, 27)
            };
        }

        private void ApplyPageLayout(int index)
        {
            (double left, double top, double width, double height, Thickness textMargin) = index switch
            {
                0 or 1 => (73, 106, 483, 287, new Thickness(48, 36, 68, 43)),
                2 => (80, 105, 525, 330, new Thickness(52, 39, 70, 48)),
                3 or 4 => (10, 95, 575, 370, new Thickness(58, 47, 78, 58)),
                5 => (-15, 66, 625, 440, new Thickness(70, 58, 88, 68)),
                _ => (64, 94, 525, 325, new Thickness(54, 42, 72, 52))
            };

            SpeechBubblePanel.Width = width;
            SpeechBubblePanel.Height = height;
            SpeechTextHost.Margin = textMargin;
            Canvas.SetLeft(SpeechBubblePanel, left);
            Canvas.SetTop(SpeechBubblePanel, top);

            (double memoryLeft, double memoryTop) = index switch
            {
                0 => (3, 360),
                1 => (281, -31),
                2 => (33, 372),
                _ => (687, 23)
            };
            Canvas.SetLeft(MemoryDecoration, memoryLeft);
            Canvas.SetTop(MemoryDecoration, memoryTop);
            MemoryDecoration.Visibility = Visibility.Visible;

            Canvas.SetLeft(ClickAstraArcCanvas, index <= 2 ? 555 : 565);
            Canvas.SetTop(ClickAstraArcCanvas, index <= 2 ? 168 : 176);
        }

        private void RenderCurvedClickLabel(string text)
        {
            ClickAstraArcCanvas.Children.Clear();
            if (string.IsNullOrWhiteSpace(text))
                return;

            string upper = text.ToUpperInvariant();
            double fontSize = upper.Length > 28 ? 12.8 : 14.8;
            double step = Math.Min(fontSize * 0.72, 296.0 / Math.Max(1, upper.Length - 1));
            double totalWidth = step * Math.Max(0, upper.Length - 1);
            double startX = (ClickAstraArcCanvas.Width - totalWidth) / 2;

            for (int i = 0; i < upper.Length; i++)
            {
                double t = upper.Length == 1 ? 0 : (i / (double)(upper.Length - 1)) * 2 - 1;
                var letter = new TextBlock
                {
                    Text = upper[i].ToString(),
                    Foreground = new SolidColorBrush(WpfColor.FromRgb(47, 50, 115)),
                    FontSize = fontSize,
                    FontWeight = FontWeights.Bold,
                    FontFamily = starbornFont,
                    RenderTransformOrigin = new WpfPoint(0.5, 0.5),
                    RenderTransform = new RotateTransform(t * 17)
                };
                Canvas.SetLeft(letter, startX + i * step);
                Canvas.SetTop(letter, 7 + 22 * t * t);
                ClickAstraArcCanvas.Children.Add(letter);
            }
        }

        private string Localized(string key, string fallback)
        {
            if (string.IsNullOrWhiteSpace(key))
                return fallback;

            return LanguageManager.TFor(pendingLanguageCode, key, fallback, DataManager.Data.SelectedPersona);
        }

        private async Task TypeConversationAsync(string title, string body)
        {
            CancellationToken token = BeginTyping();
            SpeechTitle.Text = "";
            SpeechBody.Text = "";

            try
            {
                await TypeTextAsync(SpeechTitle, title, token, 30);
                await Task.Delay(130, token);
                await TypeTextAsync(SpeechBody, body, token, 22);
                isTyping = false;
            }
            catch (OperationCanceledException)
            {
            }
        }

        private async Task TypeAiFieldsTitleAsync(string title)
        {
            CancellationToken token = BeginTyping();
            AiFieldsTitle.Text = "";

            try
            {
                await TypeTextAsync(AiFieldsTitle, title, token, 28);
                isTyping = false;
            }
            catch (OperationCanceledException)
            {
            }
        }

        private CancellationToken BeginTyping()
        {
            typingCancellation?.Cancel();
            typingCancellation?.Dispose();
            typingCancellation = new CancellationTokenSource();
            isTyping = true;
            return typingCancellation.Token;
        }

        private static async Task TypeTextAsync(TextBlock target, string text, CancellationToken token, int baseDelay)
        {
            foreach (char character in text)
            {
                token.ThrowIfCancellationRequested();
                target.Text += character;

                int delay = character switch
                {
                    '.' or '!' or '?' => baseDelay * 4,
                    ',' or ';' or ':' => baseDelay * 2,
                    ' ' => Math.Max(5, baseDelay / 3),
                    _ => baseDelay
                };

                await Task.Delay(delay, token);
            }
        }

        private void FinishTypingImmediately()
        {
            if (!isTyping)
                return;

            CancelTyping();
            if (pageIndex == 9)
                AiFieldsTitle.Text = fullTitle;
            else
            {
                SpeechTitle.Text = fullTitle;
                SpeechBody.Text = fullBody;
            }
        }

        private void CancelTyping()
        {
            typingCancellation?.Cancel();
            typingCancellation?.Dispose();
            typingCancellation = null;
            isTyping = false;
        }

        private void AstraNextButton_Click(object sender, RoutedEventArgs e)
        {
            if (isTyping)
            {
                FinishTypingImmediately();
                return;
            }

            switch (pageIndex)
            {
                case 6:
                    if (string.IsNullOrWhiteSpace(TxtUserName.Text))
                    {
                        AstraDialogWindow.ShowMessage(
                            Localized("onboarding.validation.name.title", "Just one tiny thing"),
                            Localized("onboarding.validation.name.body", "Tell Astra what to call you first."));
                        TxtUserName.Focus();
                        return;
                    }
                    break;

                case 7:
                    if (configureAi == null)
                    {
                        AstraDialogWindow.ShowMessage(
                            Localized("onboarding.validation.choice.title", "Choose what feels right"),
                            Localized("onboarding.validation.choice.body", "Pick Yes or Later, then click Astra."));
                        return;
                    }
                    break;

                case 8 when configureAi == false:
                    pageIndex = 10;
                    RenderPage();
                    return;

                case 10:
                    SaveOnboarding();
                    _ = FinishWithFadeAsync();
                    return;
            }

            pageIndex = Math.Min(10, pageIndex + 1);
            RenderPage();
        }

        private void BtnEnglish_Click(object sender, RoutedEventArgs e)
        {
            pendingLanguageCode = "en";
            pageIndex = 2;
            RenderPage();
        }

        private void BtnVietnamese_Click(object sender, RoutedEventArgs e)
        {
            pendingLanguageCode = "vi";
            pageIndex = 2;
            RenderPage();
        }

        private void BtnAiYes_Click(object sender, RoutedEventArgs e)
        {
            configureAi = true;
            pageIndex = 8;
            RenderPage();
        }

        private void BtnAiLater_Click(object sender, RoutedEventArgs e)
        {
            configureAi = false;
            pageIndex = 8;
            RenderPage();
        }

        private void UpdateChoiceVisuals()
        {
            SetChoiceSelected(BtnEnglish, pendingLanguageCode == "en");
            SetChoiceSelected(BtnVietnamese, pendingLanguageCode == "vi");
            SetChoiceSelected(BtnAiYes, configureAi == true);
            SetChoiceSelected(BtnAiLater, configureAi == false);
        }

        private static void SetChoiceSelected(WpfButton button, bool selected)
        {
            button.Background = new SolidColorBrush(selected
                ? WpfColor.FromRgb(215, 220, 242)
                : WpfColor.FromRgb(255, 248, 215));
            button.BorderThickness = new Thickness(selected ? 4 : 3);
        }

        private void CboProvider_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsInitialized)
                return;

            UpdateModelChoices();
        }

        private void UpdateModelChoices()
        {
            string provider = CboProvider.SelectedItem as string ?? Providers[0];
            currentModelPresets = DataManager.GetModelPresetsForProvider(provider)
                .Where(model => !model.IsCustom)
                .ToList();

            string preferred = DataManager.Data.ApiModelsByProvider.TryGetValue(provider, out string? savedModel)
                ? savedModel
                : DataManager.GetDefaultModelForProvider(provider);

            CboModel.ItemsSource = currentModelPresets
                .Select(model => $"{model.Name} ({model.Id})")
                .ToList();
            int preferredIndex = currentModelPresets.FindIndex(model => model.Id == preferred);
            CboModel.SelectedIndex = preferredIndex >= 0 ? preferredIndex : (currentModelPresets.Count > 0 ? 0 : -1);
        }

        private void TxtUserName_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateNamePlaceholder();
        }

        private void UpdateNamePlaceholder()
        {
            if (TxtNamePlaceholder == null || TxtUserName == null)
                return;

            TxtNamePlaceholder.Visibility = string.IsNullOrEmpty(TxtUserName.Text)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void TxtApiKey_PasswordChanged(object sender, RoutedEventArgs e)
        {
            UpdateApiPlaceholder();
        }

        private void UpdateApiPlaceholder()
        {
            if (TxtApiPlaceholder == null || TxtApiKey == null)
                return;

            TxtApiPlaceholder.Visibility = string.IsNullOrEmpty(TxtApiKey.Password)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void SaveOnboarding()
        {
            if (previewMode)
            {
                return;
            }

            string name = TxtUserName.Text.Trim();
            DataManager.SetUserName(name, save: false);
            DataManager.Data.UiConfig.LanguageCode = pendingLanguageCode;

            if (configureAi == true && !string.IsNullOrWhiteSpace(TxtApiKey.Password))
            {
                string provider = CboProvider.SelectedItem as string ?? Providers[0];
                string model = CboModel.SelectedIndex >= 0 && CboModel.SelectedIndex < currentModelPresets.Count
                    ? currentModelPresets[CboModel.SelectedIndex].Id
                    : DataManager.GetDefaultModelForProvider(provider);
                string key = TxtApiKey.Password.Trim();

                DataManager.Data.ApiProvider = provider;
                DataManager.Data.ApiModel = model;
                DataManager.Data.ApiKey = key;
                DataManager.Data.ApiKeysByProvider[provider] = key;
                DataManager.Data.ApiModelsByProvider[provider] = model;
            }

            DataManager.SetOnboardingFinished(true);
            DataManager.SaveData();
            LanguageManager.Reload();
        }

        private async Task FinishWithFadeAsync()
        {
            AstraNextButton.IsEnabled = false;
            Window overlay = new()
            {
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                AllowsTransparency = true,
                Background = WpfBrushes.Black,
                Opacity = 0,
                ShowInTaskbar = false,
                Topmost = true,
                Left = SystemParameters.VirtualScreenLeft,
                Top = SystemParameters.VirtualScreenTop,
                Width = SystemParameters.VirtualScreenWidth,
                Height = SystemParameters.VirtualScreenHeight
            };

            overlay.Show();
            overlay.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300)));
            await Task.Delay(360);

            try
            {
                DialogResult = true;
            }
            catch (InvalidOperationException)
            {
                Close();
            }

            await Task.Delay(420);
            DoubleAnimation fadeOut = new(1, 0, TimeSpan.FromMilliseconds(460));
            fadeOut.Completed += (_, _) => overlay.Close();
            overlay.BeginAnimation(OpacityProperty, fadeOut);
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            CancelTyping();
        }

        private void PopInitialComponents()
        {
            PopElement(OuterShell, 0);
            PopElement(BrandPanel, 70);
            PopElement(TomatoCluster, 130);
            PopElement(MemoryDecoration, 190);
            PopElement(BtnClose, 250);
            PopElement(AstraNextButton, 310);
        }

        private void PopPageComponents()
        {
            if (SpeechBubblePanel.Visibility == Visibility.Visible)
                PopElement(SpeechBubblePanel, 0);
            if (LanguageChoicesPanel.Visibility == Visibility.Visible)
                PopElement(LanguageChoicesPanel, 150);
            if (NamePanel.Visibility == Visibility.Visible)
                PopElement(NamePanel, 150);
            if (AiChoicePanel.Visibility == Visibility.Visible)
                PopElement(AiChoicePanel, 150);
            if (AiFieldsPanel.Visibility == Visibility.Visible)
                PopElement(AiFieldsPanel, 0);

            DoubleAnimation astraGrow = new(0.97, 1, TimeSpan.FromMilliseconds(340))
            {
                EasingFunction = new BackEase { Amplitude = 0.18, EasingMode = EasingMode.EaseOut }
            };
            AstraButtonScale.BeginAnimation(ScaleTransform.ScaleXProperty, astraGrow);
            AstraButtonScale.BeginAnimation(ScaleTransform.ScaleYProperty, astraGrow);
        }

        private static void PopElement(FrameworkElement element, int delayMilliseconds)
        {
            element.RenderTransformOrigin = new WpfPoint(0.5, 0.5);
            ScaleTransform scale;
            if (element.RenderTransform is ScaleTransform existingScale)
            {
                scale = existingScale;
            }
            else if (element.RenderTransform is TransformGroup group)
            {
                scale = group.Children.OfType<ScaleTransform>().FirstOrDefault() ?? new ScaleTransform(0.92, 0.92);
                if (!group.Children.Contains(scale))
                    group.Children.Insert(0, scale);
            }
            else
            {
                scale = new ScaleTransform(0.92, 0.92);
                element.RenderTransform = scale;
            }

            element.Opacity = 0;
            TimeSpan begin = TimeSpan.FromMilliseconds(delayMilliseconds);
            var ease = new BackEase { Amplitude = 0.22, EasingMode = EasingMode.EaseOut };
            element.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)) { BeginTime = begin });
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.92, 1, TimeSpan.FromMilliseconds(360)) { BeginTime = begin, EasingFunction = ease });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.92, 1, TimeSpan.FromMilliseconds(360)) { BeginTime = begin, EasingFunction = ease });
        }

        private void StartDecorativeAnimations()
        {
            MemoryDecorationFloat.BeginAnimation(
                TranslateTransform.YProperty,
                LoopingAnimation(0, -7, 2200, 0));
            MemoryDecorationRotate.BeginAnimation(
                RotateTransform.AngleProperty,
                LoopingAnimation(-9, -3, 2800, 120));

            var tomatoGroup = new TransformGroup();
            var tomatoRotate = new RotateTransform(-1);
            var tomatoFloat = new TranslateTransform();
            tomatoGroup.Children.Add(tomatoRotate);
            tomatoGroup.Children.Add(tomatoFloat);
            TomatoCluster.RenderTransformOrigin = new WpfPoint(0.5, 0.5);
            TomatoCluster.RenderTransform = tomatoGroup;
            tomatoFloat.BeginAnimation(TranslateTransform.YProperty, LoopingAnimation(0, -5, 1900, 180));
            tomatoRotate.BeginAnimation(RotateTransform.AngleProperty, LoopingAnimation(-2, 2, 2700, 100));
        }

        private static DoubleAnimation LoopingAnimation(double from, double to, int durationMilliseconds, int delayMilliseconds)
        {
            return new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(durationMilliseconds))
            {
                BeginTime = TimeSpan.FromMilliseconds(delayMilliseconds),
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
        }

        private void ChoiceButton_MouseEnter(object sender, WpfMouseEventArgs e)
        {
            if (sender is WpfButton button)
                AnimateChoiceOffset(button, -6, 150);
        }

        private void ChoiceButton_MouseLeave(object sender, WpfMouseEventArgs e)
        {
            if (sender is WpfButton button)
                AnimateChoiceOffset(button, 0, 180);
        }

        private void ChoiceButton_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is WpfButton button)
                AnimateChoiceOffset(button, 2, 90);
        }

        private void ChoiceButton_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (sender is WpfButton button)
                AnimateChoiceOffset(button, button.IsMouseOver ? -6 : 0, 120);
        }

        private static void AnimateChoiceOffset(WpfButton button, double target, int durationMilliseconds)
        {
            if (button.RenderTransform is not TranslateTransform transform)
            {
                transform = new TranslateTransform();
                button.RenderTransform = transform;
            }

            transform.BeginAnimation(
                TranslateTransform.YProperty,
                new DoubleAnimation(target, TimeSpan.FromMilliseconds(durationMilliseconds))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
        }

        private void AstraNextButton_MouseEnter(object sender, WpfMouseEventArgs e) => AnimateAstraScale(1.035, 190);
        private void AstraNextButton_MouseLeave(object sender, WpfMouseEventArgs e) => AnimateAstraScale(1.0, 220);
        private void AstraNextButton_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e) => AnimateAstraScale(0.985, 90);
        private void AstraNextButton_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e) => AnimateAstraScale(AstraNextButton.IsMouseOver ? 1.035 : 1.0, 150);

        private void AnimateAstraScale(double target, int durationMilliseconds)
        {
            var ease = new BackEase { Amplitude = 0.12, EasingMode = EasingMode.EaseOut };
            AstraButtonScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(target, TimeSpan.FromMilliseconds(durationMilliseconds)) { EasingFunction = ease });
            AstraButtonScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(target, TimeSpan.FromMilliseconds(durationMilliseconds)) { EasingFunction = ease });
        }

        private static string NormalizeOnboardingLanguage(string? languageCode)
        {
            string normalized = LanguageManager.NormalizeLanguageCode(languageCode);
            return normalized.Equals("vi", StringComparison.OrdinalIgnoreCase) ? "vi" : "en";
        }

        private sealed record OnboardingPage(
            string TitleKey,
            string TitleFallback,
            string BodyKey,
            string BodyFallback,
            double TitleSize,
            double BodySize);
    }
}
