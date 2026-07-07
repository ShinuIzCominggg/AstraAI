using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;

namespace AstraCosmeris_
{
    public partial class ExitConfirmWindow : Window
    {
        private MainWindow? parentMain;

        public ExitConfirmWindow()
        {
            InitializeComponent();
            AstraWindowTransitions.EnableSoftClose(this);
            LoadDynamicImage();
        }

        public ExitConfirmWindow(MainWindow main)
        {
            InitializeComponent();
            AstraWindowTransitions.EnableSoftClose(this);
            parentMain = main;
            LoadDynamicImage();
        }

        private void LoadDynamicImage()
        {
            string state = AssetPathHelper.NormalizeSegment("mad", "mad");
            string outfit = AssetPathHelper.NormalizeOutfit(DataManager.Data.CurrentOutfit);

            if (string.IsNullOrEmpty(outfit) || outfit == "Default")
            {
                AstraImage.Source = new BitmapImage(new Uri($"/assets/{state}/{state}.png", UriKind.RelativeOrAbsolute));
            }
            else
            {
                string imagePath = Path.Combine(AssetPathHelper.AssetsRoot, state, "wardrobe", outfit, $"{state}_{outfit}.png");

                if (AssetPathHelper.IsInsideAssets(imagePath) && File.Exists(imagePath))
                {
                    AstraImage.Source = new BitmapImage(new Uri(imagePath, UriKind.Absolute));
                }
                else
                {
                    // Lùi về ảnh nhúng nếu folder bị lỗi file
                    AstraImage.Source = new BitmapImage(new Uri($"/assets/{state}/{state}.png", UriKind.RelativeOrAbsolute));
                }
            }
        }

        private void BtnStay_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private void BtnExit_Click(object sender, RoutedEventArgs e)
        {
            if (parentMain != null)
            {
                parentMain.forceClose = true;
                parentMain.Close();
            }
            else
            {
                System.Windows.Application.Current.Shutdown();
            }
            System.Windows.Application.Current.Shutdown();
        }
    }
}
