using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace AstraCosmeris_
{
    public partial class AstraSplashWindow : Window
    {
        public AstraSplashWindow()
        {
            InitializeComponent();
            System.Windows.Media.FontFamily starborn = LoadStarbornFont();
            SplashTitleAstra.FontFamily = starborn;
            SplashTitleCosmeris.FontFamily = starborn;
            LoadAstraImage();
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await Task.Delay(1000);
            PlayInitialAnimation();
            await Task.Delay(4600);
            Close();
        }

        private void PlayInitialAnimation()
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            AstraImageTranslate.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, -220, TimeSpan.FromMilliseconds(900))
            {
                EasingFunction = ease
            });

            SplashTitleAstra.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(520))
            {
                BeginTime = TimeSpan.FromMilliseconds(260),
                EasingFunction = ease
            });

            SplashTitleAstraTranslate.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-210, 0, TimeSpan.FromMilliseconds(1050))
            {
                BeginTime = TimeSpan.FromMilliseconds(260),
                EasingFunction = ease
            });

            SplashTitleCosmeris.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(520))
            {
                BeginTime = TimeSpan.FromMilliseconds(1450),
                EasingFunction = ease
            });

            SplashTitleCosmerisTranslate.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-210, 0, TimeSpan.FromMilliseconds(1050))
            {
                BeginTime = TimeSpan.FromMilliseconds(1450),
                EasingFunction = ease
            });
        }

        private static System.Windows.Media.FontFamily LoadStarbornFont()
        {
            return AstraFontManager.DisplayFont;
        }

        private void LoadAstraImage()
        {
            AstraImage.Source = AssetPathHelper.LoadBitmap("astra.jpg", 320);
        }
    }
}
