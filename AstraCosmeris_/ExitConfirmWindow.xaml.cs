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
            LanguageManager.ApplyToVisualTree(this);
            AstraWindowTransitions.EnableSoftClose(this);
            LoadDynamicImage();
        }

        public ExitConfirmWindow(MainWindow main)
        {
            InitializeComponent();
            LanguageManager.ApplyToVisualTree(this);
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
                AstraImage.Source = AssetPathHelper.LoadBitmap($"{state}/{state}.png", 420);
            }
            else
            {
                AstraImage.Source = AssetPathHelper.LoadBitmap($"{state}/wardrobe/{outfit}/{state}_{outfit}.png", 420)
                    ?? AssetPathHelper.LoadBitmap($"{state}/{state}.png", 420);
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
