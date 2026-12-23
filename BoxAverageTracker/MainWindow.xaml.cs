using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace BoxAverageTracker
{
    public partial class MainWindow : Window
    {
        #region Properties

        // "Box Hits : 0"
        public static DependencyProperty BoxHitsFontFamilyProperty = DependencyProperty.Register("BoxHitsFontFamily", typeof(System.Windows.Media.FontFamily), typeof(MainWindow), new PropertyMetadata(new System.Windows.Media.FontFamily(), SaveApplicationConfig));
        public static DependencyProperty BoxHitsForegroundProperty = DependencyProperty.Register("BoxHitsForeground", typeof(System.Windows.Media.Brush), typeof(MainWindow), new PropertyMetadata(System.Windows.Media.Brushes.White, SaveApplicationConfig));
        public static DependencyProperty BoxHitsSizeProperty = DependencyProperty.Register("BoxHitsSize", typeof(float), typeof(MainWindow), new PropertyMetadata(30f, SaveApplicationConfig));
        public static DependencyProperty BoxHitsFontWeightProperty = DependencyProperty.Register("BoxHitsFontWeight", typeof(FontWeight), typeof(MainWindow), new PropertyMetadata(FontWeights.Normal, SaveApplicationConfig));
        public static DependencyProperty BoxHitsFontStyleProperty = DependencyProperty.Register("BoxHitsFontStyle", typeof(FontStyle), typeof(MainWindow), new PropertyMetadata(FontStyles.Normal, SaveApplicationConfig));

        public System.Windows.Media.FontFamily BoxHitsFontFamily
        {
            get => (System.Windows.Media.FontFamily)GetValue(BoxHitsFontFamilyProperty);
            set => SetValue(BoxHitsFontFamilyProperty, value);
        }

        public System.Windows.Media.Brush BoxHitsForeground
        {
            get => (System.Windows.Media.Brush)GetValue(BoxHitsForegroundProperty);
            set => SetValue(BoxHitsForegroundProperty, value);
        }

        public FontWeight BoxHitsFontWeight
        {
            get => (FontWeight)GetValue(BoxHitsFontWeightProperty);
            set => SetValue(BoxHitsFontWeightProperty, value);
        }

        public FontStyle BoxHitsFontStyle
        {
            get => (FontStyle)GetValue(BoxHitsFontStyleProperty);
            set => SetValue(BoxHitsFontStyleProperty, value);
        }

        public float BoxHitsSize
        {
            get => (float)GetValue(BoxHitsSizeProperty);
            set => SetValue(BoxHitsSizeProperty, value);
        }

        private void SetBoxHitsFont(object sender, RoutedEventArgs e)
        {
            var color = (BoxHitsForeground as System.Windows.Media.SolidColorBrush).Color;
            System.Drawing.FontStyle fontStyle = System.Drawing.FontStyle.Regular;
            
            if (BoxHitsFontStyle == FontStyles.Italic) fontStyle = System.Drawing.FontStyle.Italic;
            if (BoxHitsFontWeight == FontWeights.Bold) fontStyle |= System.Drawing.FontStyle.Bold;
            
            var fontDialog = new System.Windows.Forms.FontDialog()
            {
                AllowVerticalFonts = false,
                MinSize = 0,
                MaxSize = 0,
                Font = new System.Drawing.Font(BoxHitsFontFamily.Source, BoxHitsSize, fontStyle),
                Color = System.Drawing.Color.FromArgb(color.A, color.R, color.G, color.B),
                ShowColor = true,
            };

            if (fontDialog.ShowDialog() != System.Windows.Forms.DialogResult.Cancel)
            {
                BoxHitsFontFamily = new System.Windows.Media.FontFamily(fontDialog.Font.FontFamily.Name);
                BoxHitsForeground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(fontDialog.Color.R, fontDialog.Color.G, fontDialog.Color.B));
                BoxHitsSize = fontDialog.Font.Size;
                BoxHitsFontStyle = fontDialog.Font.Style.HasFlag(System.Drawing.FontStyle.Italic) ? FontStyles.Italic : FontStyles.Normal;
                BoxHitsFontWeight = fontDialog.Font.Style.HasFlag(System.Drawing.FontStyle.Bold) ? FontWeights.Bold : FontWeights.Regular;
            }
        }

        // "Current : 0"
        public static DependencyProperty CurrentBoxFontFamilyProperty = DependencyProperty.Register("CurrentBoxFontFamily", typeof(System.Windows.Media.FontFamily), typeof(MainWindow), new PropertyMetadata(new System.Windows.Media.FontFamily(), SaveApplicationConfig));
        public static DependencyProperty CurrentBoxForegroundProperty = DependencyProperty.Register("CurrentBoxForeground", typeof(System.Windows.Media.Brush), typeof(MainWindow), new PropertyMetadata(System.Windows.Media.Brushes.White, SaveApplicationConfig));
        public static DependencyProperty CurrentBoxSizeProperty = DependencyProperty.Register("CurrentBoxSize", typeof(float), typeof(MainWindow), new PropertyMetadata(25f, SaveApplicationConfig));
        public static DependencyProperty CurrentBoxFontWeightProperty = DependencyProperty.Register("CurrentBoxFontWeight", typeof(FontWeight), typeof(MainWindow), new PropertyMetadata(FontWeights.Normal, SaveApplicationConfig));
        public static DependencyProperty CurrentBoxFontStyleProperty = DependencyProperty.Register("CurrentBoxFontStyle", typeof(FontStyle), typeof(MainWindow), new PropertyMetadata(FontStyles.Normal, SaveApplicationConfig));

        public System.Windows.Media.FontFamily CurrentBoxFontFamily
        {
            get => (System.Windows.Media.FontFamily)GetValue(CurrentBoxFontFamilyProperty);
            set => SetValue(CurrentBoxFontFamilyProperty, value);
        }

        public System.Windows.Media.Brush CurrentBoxForeground
        {
            get => (System.Windows.Media.Brush)GetValue(CurrentBoxForegroundProperty);
            set => SetValue(CurrentBoxForegroundProperty, value);
        }

        public FontWeight CurrentBoxFontWeight
        {
            get => (FontWeight)GetValue(CurrentBoxFontWeightProperty);
            set => SetValue(CurrentBoxFontWeightProperty, value);
        }

        public FontStyle CurrentBoxFontStyle
        {
            get => (FontStyle)GetValue(CurrentBoxFontStyleProperty);
            set => SetValue(CurrentBoxFontStyleProperty, value);
        }

        public float CurrentBoxSize
        {
            get => (float)GetValue(CurrentBoxSizeProperty);
            set => SetValue(CurrentBoxSizeProperty, value);
        }

        private void SetCurrentBoxFont(object sender, RoutedEventArgs e)
        {
            var color = (CurrentBoxForeground as System.Windows.Media.SolidColorBrush).Color;
            System.Drawing.FontStyle fontStyle = System.Drawing.FontStyle.Regular;
            
            if (CurrentBoxFontStyle == FontStyles.Italic) fontStyle = System.Drawing.FontStyle.Italic;
            if (CurrentBoxFontWeight == FontWeights.Bold) fontStyle |= System.Drawing.FontStyle.Bold;
            
            var fontDialog = new System.Windows.Forms.FontDialog()
            {
                AllowVerticalFonts = false,
                MinSize = 0,
                MaxSize = 0,
                Font = new System.Drawing.Font(CurrentBoxFontFamily.Source, CurrentBoxSize, fontStyle),
                Color = System.Drawing.Color.FromArgb(color.A, color.R, color.G, color.B),
                ShowColor = true,
            };
            
            if (fontDialog.ShowDialog() != System.Windows.Forms.DialogResult.Cancel)
            {
                CurrentBoxFontFamily = new System.Windows.Media.FontFamily(fontDialog.Font.FontFamily.Name);
                CurrentBoxForeground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(fontDialog.Color.R, fontDialog.Color.G, fontDialog.Color.B));
                CurrentBoxSize = fontDialog.Font.Size;
                CurrentBoxFontStyle = fontDialog.Font.Style.HasFlag(System.Drawing.FontStyle.Italic) ? FontStyles.Italic : FontStyles.Normal;
                CurrentBoxFontWeight = fontDialog.Font.Style.HasFlag(System.Drawing.FontStyle.Bold) ? FontWeights.Bold : FontWeights.Regular;
            }
        }

        // "Trade : 0"
        public static DependencyProperty CurrentTradeFontFamilyProperty = DependencyProperty.Register("CurrentTradeFontFamily", typeof(System.Windows.Media.FontFamily), typeof(MainWindow), new PropertyMetadata(new System.Windows.Media.FontFamily(), SaveApplicationConfig));
        public static DependencyProperty CurrentTradeForegroundProperty = DependencyProperty.Register("CurrentTradeForeground", typeof(System.Windows.Media.Brush), typeof(MainWindow), new PropertyMetadata(System.Windows.Media.Brushes.White, SaveApplicationConfig));
        public static DependencyProperty CurrentTradeSizeProperty = DependencyProperty.Register("CurrentTradeSize", typeof(float), typeof(MainWindow), new PropertyMetadata(25f, SaveApplicationConfig));
        public static DependencyProperty CurrentTradeFontWeightProperty = DependencyProperty.Register("CurrentTradeFontWeight", typeof(FontWeight), typeof(MainWindow), new PropertyMetadata(FontWeights.Normal, SaveApplicationConfig));
        public static DependencyProperty CurrentTradeFontStyleProperty = DependencyProperty.Register("CurrentTradeFontStyle", typeof(FontStyle), typeof(MainWindow), new PropertyMetadata(FontStyles.Normal, SaveApplicationConfig));

        public System.Windows.Media.FontFamily CurrentTradeFontFamily
        {
            get => (System.Windows.Media.FontFamily)GetValue(CurrentTradeFontFamilyProperty);
            set => SetValue(CurrentTradeFontFamilyProperty, value);
        }

        public System.Windows.Media.Brush CurrentTradeForeground
        {
            get => (System.Windows.Media.Brush)GetValue(CurrentTradeForegroundProperty);
            set => SetValue(CurrentTradeForegroundProperty, value);
        }

        public FontWeight CurrentTradeFontWeight
        {
            get => (FontWeight)GetValue(CurrentTradeFontWeightProperty);
            set => SetValue(CurrentTradeFontWeightProperty, value);
        }

        public FontStyle CurrentTradeFontStyle
        {
            get => (FontStyle)GetValue(CurrentTradeFontStyleProperty);
            set => SetValue(CurrentTradeFontStyleProperty, value);
        }

        public float CurrentTradeSize
        {
            get => (float)GetValue(CurrentTradeSizeProperty);
            set => SetValue(CurrentTradeSizeProperty, value);
        }

        private void SetCurrentTradeFont(object sender, RoutedEventArgs e)
        {
            var color = (CurrentTradeForeground as System.Windows.Media.SolidColorBrush).Color;
            System.Drawing.FontStyle fontStyle = System.Drawing.FontStyle.Regular;
            
            if (CurrentTradeFontStyle == FontStyles.Italic) fontStyle = System.Drawing.FontStyle.Italic;
            if (CurrentTradeFontWeight == FontWeights.Bold) fontStyle |= System.Drawing.FontStyle.Bold;
            
            var fontDialog = new System.Windows.Forms.FontDialog()
            {
                AllowVerticalFonts = false,
                MinSize = 0,
                MaxSize = 0,
                Font = new System.Drawing.Font(CurrentTradeFontFamily.Source, CurrentTradeSize, fontStyle),
                Color = System.Drawing.Color.FromArgb(color.A, color.R, color.G, color.B),
                ShowColor = true,
            };

            if (fontDialog.ShowDialog() != System.Windows.Forms.DialogResult.Cancel)
            {
                CurrentTradeFontFamily = new System.Windows.Media.FontFamily(fontDialog.Font.FontFamily.Name);
                CurrentTradeForeground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(fontDialog.Color.R, fontDialog.Color.G, fontDialog.Color.B));
                CurrentTradeSize = fontDialog.Font.Size;
                CurrentTradeFontStyle = fontDialog.Font.Style.HasFlag(System.Drawing.FontStyle.Italic) ? FontStyles.Italic : FontStyles.Normal;
                CurrentTradeFontWeight = fontDialog.Font.Style.HasFlag(System.Drawing.FontStyle.Bold) ? FontWeights.Bold : FontWeights.Regular;
            }
        }

        // "Total Trades : 0"
        public static DependencyProperty TotalTradesFontFamilyProperty = DependencyProperty.Register("TotalTradesFontFamily", typeof(System.Windows.Media.FontFamily), typeof(MainWindow), new PropertyMetadata(new System.Windows.Media.FontFamily(), SaveApplicationConfig));
        public static DependencyProperty TotalTradesForegroundProperty = DependencyProperty.Register("TotalTradesForeground", typeof(System.Windows.Media.Brush), typeof(MainWindow), new PropertyMetadata(System.Windows.Media.Brushes.White, SaveApplicationConfig));
        public static DependencyProperty TotalTradesSizeProperty = DependencyProperty.Register("TotalTradesSize", typeof(float), typeof(MainWindow), new PropertyMetadata(25f, SaveApplicationConfig));
        public static DependencyProperty TotalTradesFontWeightProperty = DependencyProperty.Register("TotalTradesFontWeight", typeof(FontWeight), typeof(MainWindow), new PropertyMetadata(FontWeights.Normal, SaveApplicationConfig));
        public static DependencyProperty TotalTradesFontStyleProperty = DependencyProperty.Register("TotalTradesFontStyle", typeof(FontStyle), typeof(MainWindow), new PropertyMetadata(FontStyles.Normal, SaveApplicationConfig));

        public System.Windows.Media.FontFamily TotalTradesFontFamily
        {
            get => (System.Windows.Media.FontFamily)GetValue(TotalTradesFontFamilyProperty);
            set => SetValue(TotalTradesFontFamilyProperty, value);
        }
        public System.Windows.Media.Brush TotalTradesForeground
        {
            get => (System.Windows.Media.Brush)GetValue(TotalTradesForegroundProperty);
            set => SetValue(TotalTradesForegroundProperty, value);
        }
        public FontWeight TotalTradesFontWeight
        {
            get => (FontWeight)GetValue(TotalTradesFontWeightProperty);
            set => SetValue(TotalTradesFontWeightProperty, value);
        }
        public FontStyle TotalTradesFontStyle
        {
            get => (FontStyle)GetValue(TotalTradesFontStyleProperty);
            set => SetValue(TotalTradesFontStyleProperty, value);
        }
        public float TotalTradesSize
        {
            get => (float)GetValue(TotalTradesSizeProperty);
            set => SetValue(TotalTradesSizeProperty, value);
        }

        private void SetTotalTradesFont(object sender, RoutedEventArgs e)
        {
            var color = (TotalTradesForeground as System.Windows.Media.SolidColorBrush).Color;
            System.Drawing.FontStyle fontStyle = System.Drawing.FontStyle.Regular;
            
            if (TotalTradesFontStyle == FontStyles.Italic) fontStyle = System.Drawing.FontStyle.Italic;
            if (TotalTradesFontWeight == FontWeights.Bold) fontStyle |= System.Drawing.FontStyle.Bold;
            
            var fontDialog = new System.Windows.Forms.FontDialog()
            {
                AllowVerticalFonts = false,
                MinSize = 0,
                MaxSize = 0,
                Font = new System.Drawing.Font(TotalTradesFontFamily.Source, TotalTradesSize, fontStyle),
                Color = System.Drawing.Color.FromArgb(color.A, color.R, color.G, color.B),
                ShowColor = true,
            };

            if (fontDialog.ShowDialog() != System.Windows.Forms.DialogResult.Cancel)
            {
                TotalTradesFontFamily = new System.Windows.Media.FontFamily(fontDialog.Font.FontFamily.Name);
                TotalTradesForeground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(fontDialog.Color.R, fontDialog.Color.G, fontDialog.Color.B));
                TotalTradesSize = fontDialog.Font.Size;
                TotalTradesFontStyle = fontDialog.Font.Style.HasFlag(System.Drawing.FontStyle.Italic) ? FontStyles.Italic : FontStyles.Normal;
                TotalTradesFontWeight = fontDialog.Font.Style.HasFlag(System.Drawing.FontStyle.Bold) ? FontWeights.Bold : FontWeights.Regular;
            }
        }

        // "Worst Trades : 100 | 70"
        public static DependencyProperty WorstTradesFontFamilyProperty = DependencyProperty.Register("WorstTradesFontFamily", typeof(System.Windows.Media.FontFamily), typeof(MainWindow), new PropertyMetadata(new System.Windows.Media.FontFamily(), SaveApplicationConfig));
        public static DependencyProperty WorstTradesForegroundProperty = DependencyProperty.Register("WorstTradesForeground", typeof(System.Windows.Media.Brush), typeof(MainWindow), new PropertyMetadata(System.Windows.Media.Brushes.White, SaveApplicationConfig));
        public static DependencyProperty WorstTradesSizeProperty = DependencyProperty.Register("WorstTradesSize", typeof(float), typeof(MainWindow), new PropertyMetadata(25f, SaveApplicationConfig));
        public static DependencyProperty WorstTradesFontWeightProperty = DependencyProperty.Register("WorstTradesFontWeight", typeof(FontWeight), typeof(MainWindow), new PropertyMetadata(FontWeights.Normal, SaveApplicationConfig));
        public static DependencyProperty WorstTradesFontStyleProperty = DependencyProperty.Register("WorstTradesFontStyle", typeof(FontStyle), typeof(MainWindow), new PropertyMetadata(FontStyles.Normal, SaveApplicationConfig));

        public System.Windows.Media.FontFamily WorstTradesFontFamily
        {
            get => (System.Windows.Media.FontFamily)GetValue(WorstTradesFontFamilyProperty);
            set => SetValue(WorstTradesFontFamilyProperty, value);
        }
        public System.Windows.Media.Brush WorstTradesForeground
        {
            get => (System.Windows.Media.Brush)GetValue(WorstTradesForegroundProperty);
            set => SetValue(WorstTradesForegroundProperty, value);
        }
        public FontWeight WorstTradesFontWeight
        {
            get => (FontWeight)GetValue(WorstTradesFontWeightProperty);
            set => SetValue(WorstTradesFontWeightProperty, value);
        }
        public FontStyle WorstTradesFontStyle
        {
            get => (FontStyle)GetValue(WorstTradesFontStyleProperty);
            set => SetValue(WorstTradesFontStyleProperty, value);
        }
        public float WorstTradesSize
        {
            get => (float)GetValue(WorstTradesSizeProperty);
            set => SetValue(WorstTradesSizeProperty, value);
        }

        private void SetWorstTradesFont(object sender, RoutedEventArgs e)
        {
            var color = (WorstTradesForeground as System.Windows.Media.SolidColorBrush).Color;
            System.Drawing.FontStyle fontStyle = System.Drawing.FontStyle.Regular;

            if (WorstTradesFontStyle == FontStyles.Italic) fontStyle = System.Drawing.FontStyle.Italic;
            if (WorstTradesFontWeight == FontWeights.Bold) fontStyle |= System.Drawing.FontStyle.Bold;

            var fontDialog = new System.Windows.Forms.FontDialog()
            {
                AllowVerticalFonts = false,
                MinSize = 0,
                MaxSize = 0,
                Font = new System.Drawing.Font(WorstTradesFontFamily.Source, WorstTradesSize, fontStyle),
                Color = System.Drawing.Color.FromArgb(color.A, color.R, color.G, color.B),
                ShowColor = true,
            };

            if (fontDialog.ShowDialog() != System.Windows.Forms.DialogResult.Cancel)
            {
                WorstTradesFontFamily = new System.Windows.Media.FontFamily(fontDialog.Font.FontFamily.Name);
                WorstTradesForeground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(fontDialog.Color.R, fontDialog.Color.G, fontDialog.Color.B));
                WorstTradesSize = fontDialog.Font.Size;
                WorstTradesFontStyle = fontDialog.Font.Style.HasFlag(System.Drawing.FontStyle.Italic) ? FontStyles.Italic : FontStyles.Normal;
                WorstTradesFontWeight = fontDialog.Font.Style.HasFlag(System.Drawing.FontStyle.Bold) ? FontWeights.Bold : FontWeights.Regular;
            }
        }

        // "Best Trades : 1 | 2"
        public static DependencyProperty BestTradesFontFamilyProperty = DependencyProperty.Register("BestTradesFontFamily", typeof(System.Windows.Media.FontFamily), typeof(MainWindow), new PropertyMetadata(new System.Windows.Media.FontFamily(), SaveApplicationConfig));
        public static DependencyProperty BestTradesForegroundProperty = DependencyProperty.Register("BestTradesForeground", typeof(System.Windows.Media.Brush), typeof(MainWindow), new PropertyMetadata(System.Windows.Media.Brushes.White, SaveApplicationConfig));
        public static DependencyProperty BestTradesSizeProperty = DependencyProperty.Register("BestTradesSize", typeof(float), typeof(MainWindow), new PropertyMetadata(25f, SaveApplicationConfig));
        public static DependencyProperty BestTradesFontWeightProperty = DependencyProperty.Register("BestTradesFontWeight", typeof(FontWeight), typeof(MainWindow), new PropertyMetadata(FontWeights.Normal, SaveApplicationConfig));
        public static DependencyProperty BestTradesFontStyleProperty = DependencyProperty.Register("BestTradesFontStyle", typeof(FontStyle), typeof(MainWindow), new PropertyMetadata(FontStyles.Normal, SaveApplicationConfig));

        public System.Windows.Media.FontFamily BestTradesFontFamily
        {
            get => (System.Windows.Media.FontFamily)GetValue(BestTradesFontFamilyProperty);
            set => SetValue(BestTradesFontFamilyProperty, value);
        }
        public System.Windows.Media.Brush BestTradesForeground
        {
            get => (System.Windows.Media.Brush)GetValue(BestTradesForegroundProperty);
            set => SetValue(BestTradesForegroundProperty, value);
        }
        public FontWeight BestTradesFontWeight
        {
            get => (FontWeight)GetValue(BestTradesFontWeightProperty);
            set => SetValue(BestTradesFontWeightProperty, value);
        }
        public FontStyle BestTradesFontStyle
        {
            get => (FontStyle)GetValue(BestTradesFontStyleProperty);
            set => SetValue(BestTradesFontStyleProperty, value);
        }
        public float BestTradesSize
        {
            get => (float)GetValue(BestTradesSizeProperty);
            set => SetValue(BestTradesSizeProperty, value);
        }

        private void SetBestTradesFont(object sender, RoutedEventArgs e)
        {
            var color = (BestTradesForeground as System.Windows.Media.SolidColorBrush).Color;
            System.Drawing.FontStyle fontStyle = System.Drawing.FontStyle.Regular;

            if (BestTradesFontStyle == FontStyles.Italic) fontStyle = System.Drawing.FontStyle.Italic;
            if (BestTradesFontWeight == FontWeights.Bold) fontStyle |= System.Drawing.FontStyle.Bold;

            var fontDialog = new System.Windows.Forms.FontDialog()
            {
                AllowVerticalFonts = false,
                MinSize = 0,
                MaxSize = 0,
                Font = new System.Drawing.Font(BestTradesFontFamily.Source, BestTradesSize, fontStyle),
                Color = System.Drawing.Color.FromArgb(color.A, color.R, color.G, color.B),
                ShowColor = true,
            };

            if (fontDialog.ShowDialog() != System.Windows.Forms.DialogResult.Cancel)
            {
                BestTradesFontFamily = new System.Windows.Media.FontFamily(fontDialog.Font.FontFamily.Name);
                BestTradesForeground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(fontDialog.Color.R, fontDialog.Color.G, fontDialog.Color.B));
                BestTradesSize = fontDialog.Font.Size;
                BestTradesFontStyle = fontDialog.Font.Style.HasFlag(System.Drawing.FontStyle.Italic) ? FontStyles.Italic : FontStyles.Normal;
                BestTradesFontWeight = fontDialog.Font.Style.HasFlag(System.Drawing.FontStyle.Bold) ? FontWeights.Bold : FontWeights.Regular;
            }
        }

        // "Wunderwaffe DG-2 average : 0.00"
        public static DependencyProperty WeaponAveragesFontFamilyProperty = DependencyProperty.Register("WeaponAveragesFontFamily", typeof(System.Windows.Media.FontFamily), typeof(MainWindow), new PropertyMetadata(new System.Windows.Media.FontFamily(), SaveApplicationConfig));
        public static DependencyProperty WeaponAveragesForegroundProperty = DependencyProperty.Register("WeaponAveragesForeground", typeof(System.Windows.Media.Brush), typeof(MainWindow), new PropertyMetadata(System.Windows.Media.Brushes.White, SaveApplicationConfig));
        public static DependencyProperty WeaponAveragesSizeProperty = DependencyProperty.Register("WeaponAveragesSize", typeof(float), typeof(MainWindow), new PropertyMetadata(12.5f, SaveApplicationConfig));
        public static DependencyProperty WeaponAveragesFontWeightProperty = DependencyProperty.Register("WeaponAveragesFontWeight", typeof(FontWeight), typeof(MainWindow), new PropertyMetadata(FontWeights.Normal, SaveApplicationConfig));
        public static DependencyProperty WeaponAveragesFontStyleProperty = DependencyProperty.Register("WeaponAveragesFontStyle", typeof(FontStyle), typeof(MainWindow), new PropertyMetadata(FontStyles.Normal, SaveApplicationConfig));

        public System.Windows.Media.FontFamily WeaponAveragesFontFamily
        {
            get => (System.Windows.Media.FontFamily)GetValue(WeaponAveragesFontFamilyProperty);
            set => SetValue(WeaponAveragesFontFamilyProperty, value);
        }

        public System.Windows.Media.Brush WeaponAveragesForeground
        {
            get => (System.Windows.Media.Brush)GetValue(WeaponAveragesForegroundProperty);
            set => SetValue(WeaponAveragesForegroundProperty, value);
        }

        public float WeaponAveragesSize
        {
            get => (float)GetValue(WeaponAveragesSizeProperty);
            set => SetValue(WeaponAveragesSizeProperty, value);
        }

        public FontWeight WeaponAveragesFontWeight
        {
            get => (FontWeight)GetValue(WeaponAveragesFontWeightProperty);
            set => SetValue(WeaponAveragesFontWeightProperty, value);
        }

        public FontStyle WeaponAveragesFontStyle
        {
            get => (FontStyle)GetValue(WeaponAveragesFontStyleProperty);
            set => SetValue(WeaponAveragesFontStyleProperty, value);
        }

        private void SetWeaponAveragesFont(object sender, RoutedEventArgs e)
        {
            var color = (WeaponAveragesForeground as System.Windows.Media.SolidColorBrush).Color;
            System.Drawing.FontStyle fontStyle = System.Drawing.FontStyle.Regular;

            if (WeaponAveragesFontStyle == FontStyles.Italic) fontStyle = System.Drawing.FontStyle.Italic;
            if (WeaponAveragesFontWeight == FontWeights.Bold) fontStyle = System.Drawing.FontStyle.Bold;

            var fontDialog = new System.Windows.Forms.FontDialog()
            {
                AllowVerticalFonts = false,
                MinSize = 0,
                MaxSize = 0,
                Font = new System.Drawing.Font(WeaponAveragesFontFamily.Source, WeaponAveragesSize, fontStyle),
                Color = System.Drawing.Color.FromArgb(color.A, color.R, color.G, color.B),
                ShowColor = true,
            };

            if (fontDialog.ShowDialog() != System.Windows.Forms.DialogResult.Cancel)
            {
                WeaponAveragesFontFamily = new System.Windows.Media.FontFamily(fontDialog.Font.FontFamily.Name);
                WeaponAveragesForeground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(fontDialog.Color.R, fontDialog.Color.G, fontDialog.Color.B));
                WeaponAveragesSize = fontDialog.Font.Size;
                WeaponAveragesFontStyle = fontDialog.Font.Style.HasFlag(System.Drawing.FontStyle.Italic) ? FontStyles.Italic : FontStyles.Normal;
                WeaponAveragesFontWeight = fontDialog.Font.Style.HasFlag(System.Drawing.FontStyle.Bold) ? FontWeights.Bold : FontWeights.Regular;
            }
        }

        // data
        public static DependencyProperty BoxHitsCountProperty = DependencyProperty.Register("BoxHitsCount", typeof(int), typeof(MainWindow), new PropertyMetadata(0));
        public static DependencyProperty WeaponAveragesProperty = DependencyProperty.Register("WeaponAverages", typeof(ObservableCollection<KeyValuePair<string, float>>), typeof(MainWindow), new PropertyMetadata(new ObservableCollection<KeyValuePair<string, float>>()));

        public static DependencyProperty CurrentBoxHitsCountProperty = DependencyProperty.Register("CurrentBoxHitsCount", typeof(int), typeof(MainWindow), new PropertyMetadata(0));
        public static DependencyProperty LastBoxHitsCountProperty = DependencyProperty.Register("LastBoxHitsCount", typeof(int), typeof(MainWindow), new PropertyMetadata(0));
        public static DependencyProperty ShowCurrentBoxHitsProperty = DependencyProperty.Register("ShowCurrentBoxHits", typeof(bool), typeof(MainWindow), new PropertyMetadata(true, SaveApplicationConfig));
        
        public static DependencyProperty CurrentTradeHitsCountProperty = DependencyProperty.Register("CurrentTradeHitsCount", typeof(int), typeof(MainWindow), new PropertyMetadata(0));
        public static DependencyProperty LastTradeHitsCountProperty = DependencyProperty.Register("LastTradeHitsCount", typeof(int), typeof(MainWindow), new PropertyMetadata(0));
        public static DependencyProperty ShowCurrentTradeHitsProperty = DependencyProperty.Register("ShowCurrentTradeHits", typeof(bool), typeof(MainWindow), new PropertyMetadata(true, SaveApplicationConfig));

        public static DependencyProperty TotalTradesCountProperty = DependencyProperty.Register("TotalTradesCount", typeof(int), typeof(MainWindow), new PropertyMetadata(0));
        public static DependencyProperty ShowTotalTradesProperty = DependencyProperty.Register("ShowTotalTrades", typeof(bool), typeof(MainWindow), new PropertyMetadata(true, SaveApplicationConfig));

        public static DependencyProperty BestTradesStringProperty = DependencyProperty.Register("BestTradesString", typeof(string), typeof(MainWindow), new PropertyMetadata(""));
        public static DependencyProperty ShowBestTradesProperty = DependencyProperty.Register("ShowBestTrades", typeof(bool), typeof(MainWindow), new PropertyMetadata(false, SaveApplicationConfig));
        public static DependencyProperty WorstTradesStringProperty = DependencyProperty.Register("WorstTradesString", typeof(string), typeof(MainWindow), new PropertyMetadata(""));
        public static DependencyProperty ShowWorstTradesProperty = DependencyProperty.Register("ShowWorstTrades", typeof(bool), typeof(MainWindow), new PropertyMetadata(false, SaveApplicationConfig));
        public static DependencyProperty MaxTradesCountProperty = DependencyProperty.Register("MaxTradesCount", typeof(int), typeof(MainWindow), new PropertyMetadata(3, SaveApplicationConfig));

        public string WorstTradesString
        {
            get => Dispatcher.Invoke(() => (string)GetValue(WorstTradesStringProperty));
            set => Dispatcher.Invoke(() => SetValue(WorstTradesStringProperty, value));
        }

        public bool ShowWorstTrades
        {
            get => Dispatcher.Invoke(() => (bool)GetValue(ShowWorstTradesProperty));
            set => Dispatcher.Invoke(() => SetValue(ShowWorstTradesProperty, value));
        }

        public string BestTradesString
        {
            get => Dispatcher.Invoke(() => (string)GetValue(BestTradesStringProperty));
            set => Dispatcher.Invoke(() => SetValue(BestTradesStringProperty, value));
        }

        public bool ShowBestTrades
        {
            get => Dispatcher.Invoke(() => (bool)GetValue(ShowBestTradesProperty));
            set => Dispatcher.Invoke(() => SetValue(ShowBestTradesProperty, value));
        }

        public int MaxTradesCount
        {
            get => Dispatcher.Invoke(() => (int)GetValue(MaxTradesCountProperty));
            set => Dispatcher.Invoke(() => SetValue(MaxTradesCountProperty, value));
        }

        private void MaxTradesCountSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (!ConfigLoaded)
            {
                return;
            }

            MaxTradesCount = (int)e.NewValue;
            UpdateTradesStrings();
        }

        private void UpdateTradesStrings()
        {
            if (IsShowingHostData) return;

            if (m_TradeHits.Count == 0)
            {
                WorstTradesString = "0";
                BestTradesString = "0";
                return;
            }

            var worst = m_TradeHits.OrderByDescending(x => x).Take(MaxTradesCount).ToList();
            var worstParts = worst.Select((v, i) => $"#{i + 1}: {v}");
            WorstTradesString = string.Join(" | ", worstParts);

            var best = m_TradeHits.OrderBy(x => x).Take(MaxTradesCount).ToList();
            var bestParts = best.Select((v, i) => $"#{i + 1}: {v}");
            BestTradesString = string.Join(" | ", bestParts);
        }

        public static DependencyProperty TotalHeightProperty = DependencyProperty.Register("TotalHeight", typeof(int), typeof(MainWindow), new PropertyMetadata(DefaultWindowHeight, SaveApplicationConfig));
        public static DependencyProperty TotalWidthProperty = DependencyProperty.Register("TotalWidth", typeof(int), typeof(MainWindow), new PropertyMetadata(DefaultWindowWidth, SaveApplicationConfig));

        public static DependencyProperty SelectedMapProperty = DependencyProperty.Register("SelectedMap", typeof(string), typeof(MainWindow), new PropertyMetadata(""));
        public static DependencyProperty AutoDisplayProperty = DependencyProperty.Register("AutoDisplay", typeof(bool), typeof(MainWindow), new PropertyMetadata(true, SaveApplicationConfig));

        public static DependencyProperty ConfigLoadedProperty = DependencyProperty.Register("ConfigLoaded", typeof(bool), typeof(MainWindow), new PropertyMetadata(false));
        public static DependencyProperty SetupFinishedProperty = DependencyProperty.Register("SetupFinished", typeof(bool), typeof(MainWindow), new PropertyMetadata(false));
        public static DependencyProperty GameConnectedStringProperty = DependencyProperty.Register("GameConnectedString", typeof(string), typeof(MainWindow), new PropertyMetadata("Game not connected"));

        private CountWeapons countWeaponsWindow = null;
        private TradeWeapons tradeWeaponsWindow = null;

        public bool ConfigLoaded
        {
            get => Dispatcher.Invoke(() => (bool)GetValue(ConfigLoadedProperty));
            set => Dispatcher.Invoke(() => SetValue(ConfigLoadedProperty, value));
        }

        public int BoxHitsCount
        {
            get => (int)GetValue(BoxHitsCountProperty);
            set => SetValue(BoxHitsCountProperty, value);
        }

        public int CurrentBoxHitsCount
        {
            get => (int)GetValue(CurrentBoxHitsCountProperty);
            set => SetValue(CurrentBoxHitsCountProperty, value);
        }

        public int LastBoxHitsCount
        {
            get => (int)GetValue(LastBoxHitsCountProperty);
            set => SetValue(LastBoxHitsCountProperty, value);
        }

        public int CurrentTradeHitsCount
        {
            get => (int)GetValue(CurrentTradeHitsCountProperty);
            set => SetValue(CurrentTradeHitsCountProperty, value);
        }

        public int LastTradeHitsCount
        {
            get => (int)GetValue(LastTradeHitsCountProperty);
            set => SetValue(LastTradeHitsCountProperty, value);
        }

        public int TotalTradesCount
        {
            get => (int)GetValue(TotalTradesCountProperty);
            set => SetValue(TotalTradesCountProperty, value);
        }

        public bool ShowCurrentBoxHits
        {
            get => Dispatcher.Invoke(() => (bool)GetValue(ShowCurrentBoxHitsProperty));
            set => Dispatcher.Invoke(() => SetValue(ShowCurrentBoxHitsProperty, value));
        }

        public bool ShowCurrentTradeHits
        {
            get => Dispatcher.Invoke(() => (bool)GetValue(ShowCurrentTradeHitsProperty));
            set => Dispatcher.Invoke(() => SetValue(ShowCurrentTradeHitsProperty, value));
        }

        public bool ShowTotalTrades
        {
            get => Dispatcher.Invoke(() => (bool)GetValue(ShowTotalTradesProperty));
            set => Dispatcher.Invoke(() => SetValue(ShowTotalTradesProperty, value));
        }

        public ObservableCollection<KeyValuePair<string, float>> WeaponAverages
        {
            get => Dispatcher.Invoke(() => (ObservableCollection<KeyValuePair<string, float>>)GetValue(WeaponAveragesProperty));
            set => Dispatcher.Invoke(() => SetValue(WeaponAveragesProperty, value));
        }

        public string SelectedMap
        {
            get => Dispatcher.Invoke(() => (string)GetValue(SelectedMapProperty));
            set => Dispatcher.Invoke(() => SetValue(SelectedMapProperty, value));
        }

        public bool AutoDisplay
        {
            get => Dispatcher.Invoke(() => (bool)GetValue(AutoDisplayProperty));
            set => Dispatcher.Invoke(() => SetValue(AutoDisplayProperty, value));
        }

        // False while the game is Black Ops 2: the window shows the box stats
        // and the header (Finish setup, co-op link) only.
        public static DependencyProperty IsBo1Property = DependencyProperty.Register("IsBo1", typeof(bool), typeof(MainWindow), new PropertyMetadata(true));
        public bool IsBo1
        {
            get => (bool)GetValue(IsBo1Property);
            set => SetValue(IsBo1Property, value);
        }
        private bool m_OwnGameIsBo1 = true;

        public int TotalHeight
        {
            get => (int)GetValue(TotalHeightProperty);
            set => SetValue(TotalHeightProperty, value);
        }

        public int TotalWidth
        {
            get => (int)GetValue(TotalWidthProperty);
            set => SetValue(TotalWidthProperty, value);
        }

        public string GameConnectedString
        {
            get => Dispatcher.Invoke(() => (string)GetValue(GameConnectedStringProperty));
            set => Dispatcher.Invoke(() => SetValue(GameConnectedStringProperty, value));
        }

        public bool SetupFinished
        {
            get => Dispatcher.Invoke(() => (bool)GetValue(SetupFinishedProperty));
            set => Dispatcher.Invoke(() => SetValue(SetupFinishedProperty, value));
        }
        #endregion

        #region Members
        private Dictionary<string, List<int>> m_WeaponsGotten = new Dictionary<string, List<int>>();
        private Dictionary<string, int> m_WeaponsBoxHits = new Dictionary<string, int>();

        private List<string> m_WeaponsToDisplay = new List<string>();
        private List<string> m_WeaponsToNotCount = new List<string>();
        private List<string> m_WeaponsBeingTraded = new List<string>();

        private List<int> m_TradeHits = new List<int>();

        private List<int> m_WhiteInventory = new List<int>();
        private List<int> m_BlueInventory = new List<int>();
        private List<int> m_YellowInventory = new List<int>();
        private List<int> m_GreenInventory = new List<int>();

        private List<int> m_WhiteAmmos = new List<int>();
        private List<int> m_BlueAmmos = new List<int>();
        private List<int> m_YellowAmmos = new List<int>();
        private List<int> m_GreenAmmos = new List<int>();

        private List<int> m_WhiteTmpInventory = new List<int>();
        private List<int> m_BlueTmpInventory = new List<int>();
        private List<int> m_YellowTmpInventory = new List<int>();
        private List<int> m_GreenTmpInventory = new List<int>();
        #endregion

        public MainWindow()
        {
            InitializeComponent();
            DataContext = this;

            Loaded += MainWindow_Loaded;
            Closed += MainWindow_Closed;
            RestoreWindowPosition();
            LocationChanged += WindowLocationChanged;
            Closing += (o, a) => SaveWindowPosition();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            if (PresentationSource.FromVisual(this) is HwndSource hwndSource)
                hwndSource.CompositionTarget.RenderMode = RenderMode.SoftwareOnly;

            base.OnSourceInitialized(e);
        }

        private void MainWindow_Closed(object sender, EventArgs e)
        {
            if (BoxHitsCount > 0 && SetupFinished)
            {
                System.Windows.Forms.DialogResult dialogResult = System.Windows.Forms.MessageBox.Show(
                    "You're closing the box hits tracker but it has registered box hits.\n" +
                    "Do you want to save the stats and the game before closing it ?",
                    "Save & Exit",
                    System.Windows.Forms.MessageBoxButtons.YesNo,
                    System.Windows.Forms.MessageBoxIcon.Question
                );

                if (dialogResult == System.Windows.Forms.DialogResult.Yes)
                {
                    SaveGame();
                    ExportGame();
                }
            }

            BoxTracker.m_ProcessHandle = null;
            BoxTracker.m_BlackOpsProcess = null;
            GameConnectedString = "Game not connected";

            Application.Current?.Shutdown();
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            ListMaps.ContextMenu = ContextMenu = (ContextMenu)Resources["MainMenu"];
            LoadApplicationConfig();
            CheckForUpdatesAtLaunch();
            ResetTracking();
            StartCycleWatcher();

            await Task.Run(() => {
                try
                {
                    UpdateTracking();
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                }
            });
        }

        private void UpdateTracking()
        {
            while (true)
            {
                if (BoxTracker.IsGameClosed())
                {
                    BoxTracker.m_ProcessHandle = null;
                    BoxTracker.m_BlackOpsProcess = null;
                    GameConnectedString = "Game not connected";
                    Thread.Sleep(1000);
                    continue;
                }

                bool boxChoosingWeapon = false;
                int timeSinceLastBoxChoose = 0;

                var game = BoxTracker.currentGame;
                int previousTime = game.TimeCount;

                int prevWhitePoints = game.WhitePoints;
                int prevWhiteKills = game.WhiteKills;
                int prevWhiteDowns = game.WhiteDowns;
                int prevWhiteRevives = game.WhiteRevives;

                int prevBluePoints = game.BluePoints;
                int prevBlueKills = game.BlueKills;
                int prevBlueDowns = game.BlueDowns;
                int prevBlueRevives = game.BlueRevives;

                int prevYellowPoints = game.YellowPoints;
                int prevYellowKills = game.YellowKills;
                int prevYellowDowns = game.YellowDowns;
                int prevYellowRevives = game.YellowRevives;

                int prevGreenPoints = game.GreenPoints;
                int prevGreenKills = game.GreenKills;
                int prevGreenDowns = game.GreenDowns;
                int prevGreenRevives = game.GreenRevives;

                InitializeInventories();

                // Black Ops 2: only the box stats (and the co-op link) are shown;
                // the cycle panels are BO1 only. A partner shows their host's game.
                bool bo1 = !(game is T6);
                Dispatcher.Invoke(() => { m_OwnGameIsBo1 = bo1; if (!m_LinkReceiving) IsBo1 = bo1; });

                while (BoxTracker.m_BlackOpsProcess != null && !BoxTracker.m_BlackOpsProcess.HasExited)
                {
                    Thread.Sleep(50);
                    GameConnectedString = string.Empty;

                    // Linked to a host: show their numbers, don't count our own.
                    if (m_LinkResyncTracking)
                    {
                        m_LinkResyncTracking = false;
                        break; // re-read the game before counting again
                    }
                    if (IsShowingHostData)
                    {
                        continue;
                    }

                    var mapId = game.MapId;
                    var mapData = BoxTracker.GetMapDataById(mapId);

                    if (mapData == null)
                    {
                        continue;
                    }

                    var timeCount = game.TimeCount;
                    // Game time going backwards also means the map restarted
                    // (in case the very first frame was missed).
                    var mapUpdated = timeCount < 50 || timeCount < previousTime || string.IsNullOrEmpty(SelectedMap) || SelectedMap != mapData.MapName;
                    var sameFrame = timeCount == previousTime;

                    // map restarted
                    if (mapUpdated)
                    {
                        previousTime = timeCount;
                        UpdateSelectedMap(mapData);
                        RefreshWeaponAverages();
                        ResetTracking();
                        continue;
                    }

                    // shouldnt be running on this map
                    if (!mapData.Allowed)
                    {
                        continue;
                    }

                    // don't check on the same frame
                    if (sameFrame)
                    {
                        continue;
                    }

                    int whitePoints = game.WhitePoints;
                    int whiteKills = game.WhiteKills;
                    int whiteDowns = game.WhiteDowns;
                    int whiteRevives = game.WhiteRevives;

                    int bluePoints = game.BluePoints;
                    int blueKills = game.BlueKills;
                    int blueDowns = game.BlueDowns;
                    int blueRevives = game.BlueRevives;

                    int yellowPoints = game.YellowPoints;
                    int yellowKills = game.YellowKills;
                    int yellowDowns = game.YellowDowns;
                    int yellowRevives = game.YellowRevives;

                    int greenPoints = game.GreenPoints;
                    int greenKills = game.GreenKills;
                    int greenDowns = game.GreenDowns;
                    int greenRevives = game.GreenRevives;

                    bool whiteHasHit = game.HasHitBox(
                        prevWhitePoints,
                        whitePoints,
                        prevWhiteKills,
                        whiteKills,
                        prevWhiteDowns,
                        whiteDowns
                    );
                    bool blueHasHit = game.HasHitBox(
                        prevBluePoints,
                        bluePoints,
                        prevBlueKills,
                        blueKills,
                        prevBlueDowns,
                        blueDowns
                    );
                    bool yellowHasHit = game.HasHitBox(
                        prevYellowPoints,
                        yellowPoints,
                        prevYellowKills,
                        yellowKills,
                        prevYellowDowns,
                        yellowDowns
                    );
                    bool greenHasHit = game.HasHitBox(
                        prevGreenPoints,
                        greenPoints,
                        prevGreenKills,
                        greenKills,
                        prevGreenDowns,
                        greenDowns
                    );
                    // Black Ops 1: the points popups decide, Evelyn's rule above
                    // is the backup (BoxCountPopups). Her extra checks (no
                    // weapon or ammo bought at the same moment) still apply below.
                    var ruleHits = new[] { whiteHasHit, blueHasHit, yellowHasHit, greenHasHit };
                    var ruleTeddies = new[]
                    {
                        HasGottenTeddyBear(prevWhitePoints, whitePoints, prevWhiteKills, whiteKills, prevWhiteRevives, whiteRevives),
                        HasGottenTeddyBear(prevBluePoints, bluePoints, prevBlueKills, blueKills, prevBlueRevives, blueRevives),
                        HasGottenTeddyBear(prevYellowPoints, yellowPoints, prevYellowKills, yellowKills, prevYellowRevives, yellowRevives),
                        HasGottenTeddyBear(prevGreenPoints, greenPoints, prevGreenKills, greenKills, prevGreenRevives, greenRevives),
                    };
                    m_BoxCount.Combine(game is T5, mapId,
                        new[] { prevWhitePoints, prevBluePoints, prevYellowPoints, prevGreenPoints },
                        new[] { whitePoints, bluePoints, yellowPoints, greenPoints },
                        ruleHits, ruleTeddies, timeCount);
                    whiteHasHit = ruleHits[0]; blueHasHit = ruleHits[1]; yellowHasHit = ruleHits[2]; greenHasHit = ruleHits[3];
                    bool boxWasHit = whiteHasHit || blueHasHit || yellowHasHit || greenHasHit;

                    bool inventoryHasChanged = HasInventoryChanged(game.WhiteInventory, m_WhiteInventory)
                        || HasInventoryChanged(game.BlueInventory, m_BlueInventory)
                        || HasInventoryChanged(game.YellowInventory, m_YellowInventory)
                        || HasInventoryChanged(game.GreenInventory, m_GreenInventory);
                    bool ammoBought = HasBoughtAmmo(game.WhiteAmmos, m_WhiteAmmos)
                        || HasBoughtAmmo(game.BlueAmmos, m_BlueAmmos)
                        || HasBoughtAmmo(game.YellowAmmos, m_YellowAmmos)
                        || HasBoughtAmmo(game.GreenAmmos, m_GreenAmmos);
                    bool refreshAverages = false;

                    if (ammoBought)
                    {
                        UpdateAmmos();
                    }

                    // box got hit
                    if (boxWasHit)
                    {
                        if (!inventoryHasChanged && !ammoBought)
                        {
                            SetBoxHits(GetBoxHits() + 1);
                            SetCurrentBoxHits(GetCurrentBoxHits() + 1);

                            boxChoosingWeapon = true;
                            timeSinceLastBoxChoose = 0;

                            m_WhiteTmpInventory = new List<int>(m_WhiteInventory);
                            m_BlueTmpInventory = new List<int>(m_BlueInventory);
                            m_YellowTmpInventory = new List<int>(m_YellowInventory);
                            m_GreenTmpInventory = new List<int>(m_GreenInventory);

                            if (SetupFinished)
                            {
                                AddBoxHitForEachWeapon(whiteHasHit, blueHasHit, yellowHasHit, greenHasHit);

                                if (!PlayersHaveAllTradingWeapons())
                                {
                                    SetCurrentTradeHits(GetCurrentTradeHits() + 1);
                                }
                            }
                        }

                        refreshAverages = true;
                    }

                    bool whiteGotTeddy = ruleTeddies[0];
                    bool blueGotTeddy = ruleTeddies[1];
                    bool yellowGotTeddy = ruleTeddies[2];
                    bool greenGotTeddy = ruleTeddies[3];

                    if (whiteGotTeddy || blueGotTeddy || yellowGotTeddy || greenGotTeddy)
                    {
                        if (!m_WeaponsToNotCount.Any(x => x == "Teddy Bear"))
                        {
                            if (SetupFinished)
                            {
                                m_WeaponsGotten["Teddy Bear"].Add(GetBoxHits());
                                refreshAverages = true;
                            }

                            SetLastBoxHits(GetCurrentBoxHits());
                            SetCurrentBoxHits(0);
                        }
                    }

                    if (inventoryHasChanged)
                    {
                        if (SetupFinished)
                        {
                            UpdateChangedWeapon();
                            refreshAverages = true;
                        }
                        UpdateInventories();
                    }

                    if (boxChoosingWeapon && timeSinceLastBoxChoose >= 70)
                    {
                        boxChoosingWeapon = false;

                        if (SetupFinished)
                        {
                            foreach (var diff in m_WhiteTmpInventory.Where(p => !m_WhiteInventory.Contains(p)))
                            {
                                AddBoxHitForSpecificWeapon(diff);
                                refreshAverages = true;
                            }

                            foreach (var diff in m_BlueTmpInventory.Where(p => !m_BlueInventory.Contains(p)))
                            {
                                AddBoxHitForSpecificWeapon(diff);
                                refreshAverages = true;
                            }

                            foreach (var diff in m_YellowTmpInventory.Where(p => !m_YellowInventory.Contains(p)))
                            {
                                AddBoxHitForSpecificWeapon(diff);
                                refreshAverages = true;
                            }

                            foreach (var diff in m_GreenTmpInventory.Where(p => !m_GreenInventory.Contains(p)))
                            {
                                AddBoxHitForSpecificWeapon(diff);
                                refreshAverages = true;
                            }
                        }

                        WeaponAverages = new ObservableCollection<KeyValuePair<string, float>>(WeaponAverages.ToList());
                    }

                    if (refreshAverages)
                    {
                        RefreshWeaponAverages();
                    }

                    previousTime = timeCount;
                    timeSinceLastBoxChoose++;

                    prevWhitePoints = whitePoints;
                    prevWhiteKills = whiteKills;
                    prevWhiteDowns = whiteDowns;
                    prevWhiteRevives = whiteRevives;

                    prevBluePoints = bluePoints;
                    prevBlueKills = blueKills;
                    prevBlueDowns = blueDowns;
                    prevBlueRevives = blueRevives;

                    prevYellowPoints = yellowPoints;
                    prevYellowKills = yellowKills;
                    prevYellowDowns = yellowDowns;
                    prevYellowRevives = yellowRevives;

                    prevGreenPoints = greenPoints;
                    prevGreenKills = greenKills;
                    prevGreenDowns = greenDowns;
                    prevGreenRevives = greenRevives;

                    UpdateAmmos();
                }
            }
        }

        private readonly BoxCountPopups m_BoxCount = new BoxCountPopups();

        private void ResetTracking()
        {
            m_BoxCount.Reset();
            SetBoxHits(0);
            SetCurrentBoxHits(0);
            SetCurrentTradeHits(0);
            SetLastTradeHits(0);
            SetLastBoxHits(0);
            SetTotalTrades(0);

            SetupFinished = false;
            BestTradesString = "0";
            WorstTradesString = "0";

            m_TradeHits = new List<int>();

            var newGotten = m_WeaponsGotten.ToDictionary(kv => kv.Key, kv => new List<int>());
            m_WeaponsGotten = newGotten;

            var newHits = m_WeaponsBoxHits.ToDictionary(kv => kv.Key, kv => 0);
            m_WeaponsBoxHits = newHits;

            WeaponAverages = new ObservableCollection<KeyValuePair<string, float>>(WeaponAverages.Select(kv => new KeyValuePair<string, float>(kv.Key, 0f)));
        }

        private void UpdateSelectedMap(MapData mapData)
        {
            string mapName = mapData.MapName;
            if (SelectedMap != mapName)
            {
                SetSelectedMap(mapName);
                m_CurrentMapData = mapData;
                m_WeaponsToDisplay = new List<string>();
                m_WeaponsBeingTraded = new List<string>(mapData.WeaponsBeingTraded);

                if (AutoDisplay)
                {
                    m_WeaponsToDisplay = new List<string>(mapData.AutoDisplayWeapons);
                }

                // Weapons chosen for this map before, if changed from the defaults.
                ApplySavedWeapons(mapName);

                InitializeWeapons();
            }
        }

        private List<string> BuildAllWeaponNames(List<MapData> maps)
        {
            var list = new List<string>();

            foreach (var map in maps)
            {
                if (map.WeaponTable == null)
                {
                    continue;
                }

                foreach (var name in map.WeaponTable.Values)
                {
                    if (string.IsNullOrEmpty(name) || list.Contains(name))
                    {
                        continue;
                    }

                    list.Add(name);
                }
            }

            return list;
        }

        private void InitializeWeapons()
        {
            var game = BoxTracker.currentGame;
            var allWeaponNames = BuildAllWeaponNames(game.MapData);
            allWeaponNames.Add("Teddy Bear");

            m_WeaponsBoxHits = allWeaponNames.ToDictionary(n => n, n => 0);
            m_WeaponsGotten = allWeaponNames.ToDictionary(n => n, n => new List<int>());
        }

        private void InitializeInventories()
        {
            var game = BoxTracker.currentGame;

            m_WhiteInventory = game.WhiteInventory;
            m_BlueInventory = game.BlueInventory;
            m_YellowInventory = game.YellowInventory;
            m_GreenInventory = game.GreenInventory;

            m_WhiteAmmos = game.WhiteAmmos;
            m_BlueAmmos = game.BlueAmmos;
            m_YellowAmmos = game.YellowAmmos;
            m_GreenAmmos = game.GreenAmmos;
        }

        private void AddBoxHitForSpecificWeapon(int weaponKey)
        {
            var dict = GetWeaponsDictionary();
            if (dict == null) return;
            if (dict.TryGetValue(weaponKey, out var weapon) && !m_WeaponsToNotCount.Any(x => x == weapon))
            {
                m_WeaponsBoxHits[weapon]++;
            }
        }

        private static void SaveApplicationConfig(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            MainWindow mainWindow = (MainWindow)d;
            mainWindow.SaveApplicationConfig();
        }

        private bool HasGottenTeddyBear(int previousPoints, int pointsCount, int previousKills, int killsCount, int previousRevives, int revivesCount)
        {
            return previousPoints - pointsCount == -950
                && killsCount - previousKills == 0
                && SelectedMap != "Moon"
                && previousRevives == revivesCount;
        }

        private void AddBoxHitForEachWeapon(bool whiteHasHit, bool blueHasHit, bool yellowHasHit, bool greenHasHit)
        {
            var dict = GetWeaponsDictionary();
            if (dict == null) return;
            ManageMapAverages(dict, whiteHasHit, blueHasHit, yellowHasHit, greenHasHit);
        }

        private bool IsBlockedByExclusivity(string weaponName, Dictionary<int, string> weaponsDictionary)
        {
            var game = BoxTracker.currentGame;

            foreach (var group in game.ExclusiveGroups)
            {
                if (!group.Contains(weaponName))
                {
                    continue;
                }

                // t6 specific thing
                if (weaponName == "Ray Gun MKII" &&
                    game.MapsAllowingMultipleMKII.Contains(SelectedMap))
                {
                    return false;
                }

                bool someoneHasGroupWeapon =
                    m_WhiteInventory.Any(id => weaponsDictionary.TryGetValue(id, out var w) && group.Contains(w)) ||
                    m_BlueInventory.Any(id => weaponsDictionary.TryGetValue(id, out var w) && group.Contains(w)) ||
                    m_YellowInventory.Any(id => weaponsDictionary.TryGetValue(id, out var w) && group.Contains(w)) ||
                    m_GreenInventory.Any(id => weaponsDictionary.TryGetValue(id, out var w) && group.Contains(w));

                if (someoneHasGroupWeapon)
                {
                    return true;
                }
            }

            return false;
        }

        private void ManageMapAverages(Dictionary<int, string> weaponsDictionary, bool whiteHasHit, bool blueHasHit, bool yellowHasHit, bool greenHasHit)
        {
            var game = BoxTracker.currentGame;
            var checkedWeapons = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var kv in weaponsDictionary)
            {
                string weaponName = kv.Value;
                if (checkedWeapons.Contains(weaponName)) continue;
                checkedWeapons.Add(weaponName);

                if (IsBlockedByExclusivity(weaponName, weaponsDictionary))
                {
                    continue;
                }

                bool inAnyInventory = m_WhiteInventory.Any(x => weaponsDictionary.ContainsKey(x) && weaponsDictionary[x] == weaponName)
                                   || m_BlueInventory.Any(x => weaponsDictionary.ContainsKey(x) && weaponsDictionary[x] == weaponName)
                                   || m_YellowInventory.Any(x => weaponsDictionary.ContainsKey(x) && weaponsDictionary[x] == weaponName)
                                   || m_GreenInventory.Any(x => weaponsDictionary.ContainsKey(x) && weaponsDictionary[x] == weaponName);

                bool isSpecial = game.SpecialWeaponNames.Contains(weaponsDictionary[kv.Key]);
                if (!inAnyInventory && isSpecial)
                {
                    if (!m_WeaponsToNotCount.Any(x => x == weaponName)) m_WeaponsBoxHits[weaponName]++;
                    continue;
                }

                if (!m_WhiteInventory.Any(x => weaponsDictionary.ContainsKey(x) && weaponsDictionary[x] == weaponName) && whiteHasHit && !isSpecial)
                {
                    if (!m_WeaponsToNotCount.Any(x => x == weaponName)) m_WeaponsBoxHits[weaponName]++;
                    continue;
                }

                if (!m_BlueInventory.Any(x => weaponsDictionary.ContainsKey(x) && weaponsDictionary[x] == weaponName) && blueHasHit && !isSpecial)
                {
                    if (!m_WeaponsToNotCount.Any(x => x == weaponName)) m_WeaponsBoxHits[weaponName]++;
                    continue;
                }

                if (!m_YellowInventory.Any(x => weaponsDictionary.ContainsKey(x) && weaponsDictionary[x] == weaponName) && yellowHasHit && !isSpecial)
                {
                    if (!m_WeaponsToNotCount.Any(x => x == weaponName)) m_WeaponsBoxHits[weaponName]++;
                    continue;
                }

                if (!m_GreenInventory.Any(x => weaponsDictionary.ContainsKey(x) && weaponsDictionary[x] == weaponName) && greenHasHit && !isSpecial)
                {
                    if (!m_WeaponsToNotCount.Any(x => x == weaponName)) m_WeaponsBoxHits[weaponName]++;
                }
            }

            if (!BoxTracker.currentGame.MapsWithoutTeddyBears.Contains(SelectedMap))
            {
                if (!m_WeaponsToNotCount.Any(x => x == "Teddy Bear"))
                {
                    m_WeaponsBoxHits["Teddy Bear"]++;
                }
            }
        }

        private bool HasInventoryChanged(List<int> inventoryA, List<int> inventoryB)
        {
            if (inventoryB.Count() > inventoryA.Count())
            {
                return false;
            }

            for (int i = 0; i < inventoryA.Count(); i++)
            {
                if (inventoryB[i] != inventoryA[i])
                {
                    return true;
                }
            }

            return false;
        }

        private bool HasBoughtAmmo(List<int> ammosA, List<int> ammosB)
        {
            for (int i = 0; i < ammosA.Count(); i++)
            {
                if (ammosB[i] < ammosA[i]) return true;
            }

            return false;
        }

        private void UpdateAmmos()
        {
            var game = BoxTracker.currentGame;
            m_WhiteAmmos = game.WhiteAmmos;
            m_BlueAmmos = game.BlueAmmos;
            m_YellowAmmos = game.YellowAmmos;
            m_GreenAmmos = game.GreenAmmos;
        }

        private void UpdateChangedWeapon()
        {
            int changedWeaponId = GetChangedWeaponId();
            if (changedWeaponId == -1)
            {
                return;
            }

            var dict = GetWeaponsDictionary();
            var dictContains = dict.ContainsKey(changedWeaponId);
            if (dict != null && dict.ContainsKey(changedWeaponId))
            {
                string mapId = BoxTracker.currentGame.MapId;
                var papSet = BoxTracker.GetMapDataById(mapId).UpgradedWeaponIds;
                bool isPap = papSet != null && papSet.Contains(changedWeaponId);

                if (!isPap)
                {
                    string gottenWeapon = dict[changedWeaponId];
                    if (!m_WeaponsToNotCount.Any(x => x == gottenWeapon))
                    {
                        m_WeaponsGotten[gottenWeapon].Add(GetBoxHits());
                    }

                    if (m_WeaponsBeingTraded.Any(x => x == gottenWeapon))
                    {
                        // current
                        int tradeHits = GetCurrentTradeHits();
                        SetLastTradeHits(tradeHits);
                        SetCurrentTradeHits(0);

                        // total
                        SetTotalTrades(GetTotalTrades() + 1);

                        // worst
                        m_TradeHits.Add(tradeHits);
                        m_TradeHits = m_TradeHits.OrderByDescending(x => x).ToList();
                        UpdateTradesStrings();
                    }
                }
            }

            UpdateInventories();
        }

        private int GetChangedWeaponId()
        {
            var game = BoxTracker.currentGame;
            var whiteSlots = game.WhiteInventory;

            for (int i = 0; i < whiteSlots.Count(); i++)
            {
                int read = whiteSlots[i];
                if (m_WhiteInventory[i] != read) return read;
            }

            var blueSlots = game.BlueInventory;
            for (int i = 0; i < blueSlots.Count(); i++)
            {
                int read = blueSlots[i];
                if (m_BlueInventory[i] != read) return read;
            }

            var yellowSlots = game.YellowInventory;
            for (int i = 0; i < yellowSlots.Count(); i++)
            {
                int read = yellowSlots[i];
                if (m_YellowInventory[i] != read) return read;
            }

            var greenSlots = game.GreenInventory;
            for (int i = 0; i < greenSlots.Count(); i++)
            {
                int read = greenSlots[i];
                if (m_GreenInventory[i] != read) return read;
            }

            return -1;
        }

        private void UpdateInventories()
        {
            var game = BoxTracker.currentGame;
            m_WhiteInventory = game.WhiteInventory;
            m_BlueInventory = game.BlueInventory;
            m_YellowInventory = game.YellowInventory;
            m_GreenInventory = game.GreenInventory;
        }

        private Dictionary<int, string> GetWeaponsDictionary()
        {
            var mapData = BoxTracker.GetMapDataByName(SelectedMap);
            bool valid = mapData != null;
            return valid ? mapData.WeaponTable : null;
        }

        private bool PlayersHaveAllTradingWeapons()
        {
            if (m_WeaponsBeingTraded == null || m_WeaponsBeingTraded.Count == 0) return true;

            var dict = GetWeaponsDictionary();
            if (dict == null) return false;

            foreach (var weaponName in m_WeaponsBeingTraded)
            {
                var idsForWeapon = dict.Where(kv => string.Equals(kv.Value, weaponName, StringComparison.OrdinalIgnoreCase)).Select(kv => kv.Key).ToList();
                if (!idsForWeapon.Any())
                {
                    return false;
                }

                bool present = idsForWeapon.Any(id =>
                    m_WhiteInventory.Contains(id) ||
                    m_BlueInventory.Contains(id) ||
                    m_YellowInventory.Contains(id) ||
                    m_GreenInventory.Contains(id));

                if (!present) return false;
            }

            return true;
        }

        private void RefreshWeaponAverages()
        {
            if (IsShowingHostData) return;

            var weaponAverages = new ObservableCollection<KeyValuePair<string, float>>();

            foreach (var wtd in m_WeaponsToDisplay)
            {
                float divider = m_WeaponsGotten.ContainsKey(wtd) && m_WeaponsGotten[wtd].Count > 0 ? m_WeaponsGotten[wtd].Count : 1;
                float avg = m_WeaponsBoxHits.ContainsKey(wtd) ? ((float)m_WeaponsBoxHits[wtd]) / divider : 0f;
                weaponAverages.Add(new KeyValuePair<string, float>(wtd, avg));
            }

            WeaponAverages = weaponAverages;
        }

        private int GetBoxHits()
        {
            return Application.Current.Dispatcher.Invoke(() => BoxHitsCount);
        }

        private void SetBoxHits(int value)
        {
            Application.Current.Dispatcher.Invoke(() => (BoxHitsCount = value));
        }

        private int GetCurrentBoxHits() => Application.Current.Dispatcher.Invoke(() => CurrentBoxHitsCount);
        private int GetCurrentTradeHits() => Application.Current.Dispatcher.Invoke(() => CurrentTradeHitsCount);
        private int GetTotalTrades() => Application.Current.Dispatcher.Invoke(() => TotalTradesCount);

        private void SetCurrentBoxHits(int value) => Application.Current.Dispatcher.Invoke(() => (CurrentBoxHitsCount = value));
        private void SetLastBoxHits(int value) => Application.Current.Dispatcher.Invoke(() => (LastBoxHitsCount = value));
        private void SetTotalTrades(int value) => Application.Current.Dispatcher.Invoke(() => (TotalTradesCount = value));

        private void SetCurrentTradeHits(int value) => Application.Current.Dispatcher.Invoke(() => (CurrentTradeHitsCount = value));
        private void SetLastTradeHits(int value) => Application.Current.Dispatcher.Invoke(() => (LastTradeHitsCount = value));

        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                DragMove();
                SaveWindowPosition(); // remember where it was moved to
            }
        }

        private void RightClick_Export(object sender, RoutedEventArgs e) => ExportGame();
        private void RightClick_Exit(object sender, RoutedEventArgs e) => BoxAverageTrackerWindow.Close();

        private void SetSelectedMap(string map)
        {
            Dispatcher.Invoke(() =>
            {
                if (SelectedMap != map) SelectedMap = map;
            });
        }

        private void ExportGame()
        {
            string currentDir = Directory.GetCurrentDirectory();
            string filename = SelectedMap + "_" + (DateTime.Now.ToString().Replace("/", "_").Replace(":", "-")) + ".txt";
            string createdFilepath = Path.Combine(currentDir, filename);

            var toWrite = new StringWriter();

            toWrite.WriteLine("Total hits : " + BoxHitsCount);
            toWrite.WriteLine("Current hits : " + CurrentBoxHitsCount);
            toWrite.WriteLine("Current trade hits : " + CurrentTradeHitsCount);
            toWrite.WriteLine("Total trades : " + TotalTradesCount);

            foreach (var weapon in m_WeaponsGotten)
            {
                if (weapon.Value.Count > 0)
                {
                    toWrite.WriteLine($"{weapon.Key}= {weapon.Value.Count} (Average = {(float)m_WeaponsBoxHits[weapon.Key] / (float)weapon.Value.Count})");
                }
            }

            File.WriteAllText(createdFilepath, toWrite.ToString());
            Process.Start(createdFilepath);
        }

        private void LoadGame(object sender, RoutedEventArgs e) => LoadGame();

        private void LoadGame()
        {
            var openFileDialog = new System.Windows.Forms.OpenFileDialog();
            if (openFileDialog.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;

            string[] fileText = File.ReadAllLines(openFileDialog.FileName);
            string map = fileText.FirstOrDefault(x => x.StartsWith("Map="))?.Substring("Map=".Length) ?? "";
            string setup = fileText.FirstOrDefault(x => x.StartsWith("Setup="))?.Substring("Setup=".Length) ?? "False";
            string totalHits = fileText.FirstOrDefault(x => x.StartsWith("Total hits="))?.Substring("Total hits=".Length) ?? "0";
            string currentHits = fileText.FirstOrDefault(x => x.StartsWith("Current hits="))?.Substring("Current hits=".Length) ?? "0";
            string tradeHits = fileText.FirstOrDefault(x => x.StartsWith("Current trade hits="))?.Substring("Current trade hits=".Length) ?? "0";
            string tradesCount = fileText.FirstOrDefault(x => x.StartsWith("Total trades="))?.Substring("Total trades=".Length) ?? "0";

            var weaponsHits = new Dictionary<string, int>(m_WeaponsBoxHits);
            var weaponsGotten = new Dictionary<string, List<int>>(m_WeaponsGotten);

            foreach (string line in fileText)
            {
                if (line.StartsWith("WG-"))
                {
                    int equalLoc = line.IndexOf("=", StringComparison.Ordinal);
                    string weaponName = line.Substring("WG-".Length, equalLoc - "WG-".Length);
                    List<int> gotten = line.Substring(line.LastIndexOf('=') + 1).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList();
                    weaponsGotten[weaponName] = gotten;
                }
                else if (line.StartsWith("WH-"))
                {
                    int equalLoc = line.IndexOf("=", StringComparison.Ordinal);
                    string weaponName = line.Substring("WH-".Length, equalLoc - "WH-".Length);
                    int hits = int.Parse(line.Substring(line.LastIndexOf('=') + 1));
                    weaponsHits[weaponName] = hits;
                }
            }

            SelectedMap = map;
            SetBoxHits(int.Parse(totalHits));
            m_WeaponsBoxHits = weaponsHits;
            m_WeaponsGotten = weaponsGotten;
            SetupFinished = bool.Parse(setup);

            CurrentBoxHitsCount = int.Parse(currentHits);
            CurrentTradeHitsCount = int.Parse(tradeHits);
            TotalTradesCount = int.Parse(tradesCount);

            RefreshWeaponAverages();

            // The drops, box order, special rounds and the rest (BO1): shown
            // as soon as the tracker is on that map.
            if (ReadTrackerState(fileText) && m_CycleMapId != fileText.FirstOrDefault(x => x.StartsWith(StateMapKey))?.Substring(StateMapKey.Length))
                System.Windows.Forms.MessageBox.Show("Box stats loaded. The drops, box order and special rounds will show once you load into " + map + ".", "Load game");
        }

        private void SaveGame(object sender, RoutedEventArgs e) => SaveGame();

        private void SaveGame()
        {
            string currentDir = Directory.GetCurrentDirectory();
            string fileName = "Saved_" + SelectedMap + "_" + (DateTime.Now.ToString().Replace("/", "_").Replace(":", "-")) + ".txt";
            string createdFilePath = Path.Combine(currentDir, fileName);

            var toWrite = new StringWriter();
            toWrite.WriteLine("Map=" + SelectedMap);
            toWrite.WriteLine();
            toWrite.WriteLine("Setup=" + SetupFinished);
            toWrite.WriteLine();
            toWrite.WriteLine("Total hits=" + BoxHitsCount);
            toWrite.WriteLine();
            toWrite.WriteLine("Current hits=" + CurrentBoxHitsCount);
            toWrite.WriteLine();
            toWrite.WriteLine("Current trade hits=" + CurrentTradeHitsCount);
            toWrite.WriteLine();
            toWrite.WriteLine("Total trades=" + TotalTradesCount);
            toWrite.WriteLine();

            foreach (var weapon in m_WeaponsGotten)
            {
                if (weapon.Value.Count > 0)
                {
                    toWrite.WriteLine("WG-" + weapon.Key + "=" + string.Join(",", weapon.Value));
                }
            }
            toWrite.WriteLine();

            foreach (var weapon in m_WeaponsBoxHits)
            {
                toWrite.WriteLine("WH-" + weapon.Key + "=" + weapon.Value);
            }

            // Everything else this tracker knows about the game (BO1).
            WriteTrackerState(toWrite);

            File.WriteAllText(createdFilePath, toWrite.ToString());
            Process.Start(createdFilePath);
        }

        private void ToggleSetupFinished(object sender, RoutedEventArgs e)
        {
            if (IsShowingHostData && sender is MenuItem linked) { SendSetupToHost(linked.IsChecked); return; }
            if (sender is MenuItem menuItem) SetupFinished = menuItem.IsChecked;
        }

        // The "Finish setup" button at the top of the panel: flips the same setting.
        // Clicking again undoes it. A linked partner's click sets the host's.
        private void SetupButtonClick(object sender, RoutedEventArgs e)
        {
            if (IsShowingHostData)
            {
                SendSetupToHost(!(bool)GetValue(SetupFinishedProperty));
                return;
            }
            SetupFinished = !SetupFinished;
        }

        private void AutoDisplayClick(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem) AutoDisplay = menuItem.IsChecked;
        }

        private void ToggleShowCurrentBoxHits(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem) ShowCurrentBoxHits = menuItem.IsChecked;
        }

        private void ToggleShowCurrentTradeHits(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem) ShowCurrentTradeHits = menuItem.IsChecked;
        }

        private void ToggleShowTotalTrades(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem) ShowTotalTrades = menuItem.IsChecked;
        }

        private void ToggleShowWorstTrades(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem) ShowWorstTrades = menuItem.IsChecked;
        }

        private void ToggleShowBestTrades(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem menuItem) ShowBestTrades = menuItem.IsChecked;
        }

        private void AboutClick(object sender, RoutedEventArgs e)
        {
            System.Windows.Forms.MessageBox.Show("T5 Complete Tracker (T5CT) " + AppVersionText + " by CRAFTEDsam\nBased on Box Average Tracker 2.3 by Evelyn", "About", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Information);
        }

        string GetConfigValue(string[] configText, string key, string defaultValue)
        {
            var line = configText.FirstOrDefault(x => x.StartsWith(key + "="));
            return line == null ? defaultValue : line.Substring(key.Length + 1);
        }

        private void LoadApplicationConfig()
        {
            string filePath = Path.Combine(Directory.GetCurrentDirectory(), "ApplicationConfig.txt");
            // A fresh download has no settings file yet: keep the defaults,
            // and let the first change create the file (it used to never be
            // created, so nothing was ever saved).
            if (!File.Exists(filePath)) { ConfigLoaded = true; return; }

            string[] fileText = File.ReadAllLines(filePath);

            string boxHitsFont = GetConfigValue(fileText, "BoxHitsFont", "");
            string boxHitsColor = GetConfigValue(fileText, "BoxHitsColor", "#FFFFFFFF");
            string boxHitsSize = GetConfigValue(fileText, "BoxHitsSize", "30");
            string boxHitsStyle = GetConfigValue(fileText, "BoxHitsStyle", "Normal");
            string boxHitsWeight = GetConfigValue(fileText, "BoxHitsWeight", "Normal");

            string currentBoxFont = GetConfigValue(fileText, "CurrentBoxFont", "");
            string currentBoxColor = GetConfigValue(fileText, "CurrentBoxColor", "#FFFFFFFF");
            string currentBoxSize = GetConfigValue(fileText, "CurrentBoxSize", "25");
            string currentBoxStyle = GetConfigValue(fileText, "CurrentBoxStyle", "Normal");
            string currentBoxWeight = GetConfigValue(fileText, "CurrentBoxWeight", "Normal");

            string currentTradeFont = GetConfigValue(fileText, "CurrentTradeFont", currentBoxFont);
            string currentTradeColor = GetConfigValue(fileText, "CurrentTradeColor", currentBoxColor);
            string currentTradeSize = GetConfigValue(fileText, "CurrentTradeSize", currentBoxSize);
            string currentTradeStyle = GetConfigValue(fileText, "CurrentTradeStyle", currentBoxStyle);
            string currentTradeWeight = GetConfigValue(fileText, "CurrentTradeWeight", currentBoxWeight);

            string totalTradesFont = GetConfigValue(fileText, "TotalTradesFont", currentBoxFont);
            string totalTradesColor = GetConfigValue(fileText, "TotalTradesColor", currentBoxColor);
            string totalTradesSize = GetConfigValue(fileText, "TotalTradesSize", currentBoxSize);
            string totalTradesStyle = GetConfigValue(fileText, "TotalTradesStyle", currentBoxStyle);
            string totalTradesWeight = GetConfigValue(fileText, "TotalTradesWeight", currentBoxWeight);

            string worstTradesFont = GetConfigValue(fileText, "WorstTradesFont", currentBoxFont);
            string worstTradesColor = GetConfigValue(fileText, "WorstTradesColor", currentBoxColor);
            string worstTradesSize = GetConfigValue(fileText, "WorstTradesSize", currentBoxSize);
            string worstTradesStyle = GetConfigValue(fileText, "WorstTradesStyle", currentBoxStyle);
            string worstTradesWeight = GetConfigValue(fileText, "WorstTradesWeight", currentBoxWeight);

            string bestTradesFont = GetConfigValue(fileText, "BestTradesFont", currentBoxFont);
            string bestTradesColor = GetConfigValue(fileText, "BestTradesColor", currentBoxColor);
            string bestTradesSize = GetConfigValue(fileText, "BestTradesSize", currentBoxSize);
            string bestTradesStyle = GetConfigValue(fileText, "BestTradesStyle", currentBoxStyle);
            string bestTradesWeight = GetConfigValue(fileText, "BestTradesWeight", currentBoxWeight);

            string averagesFont = GetConfigValue(fileText, "AveragesFont", "");
            string averagesColor = GetConfigValue(fileText, "AveragesColor", "#FFFFFFFF");
            string averagesSize = GetConfigValue(fileText, "AveragesSize", "12.5");
            string averagesStyle = GetConfigValue(fileText, "AveragesStyle", "Normal");
            string averagesWeight = GetConfigValue(fileText, "AveragesWeight", "Normal");

            string totalHeight = GetConfigValue(fileText, "TotalHeight", DefaultWindowHeight.ToString());
            string totalWidth = GetConfigValue(fileText, "TotalWidth", DefaultWindowWidth.ToString());
            string autoDisplay = GetConfigValue(fileText, "AutoDisplay", "True");
            string showCurrentBoxHits = GetConfigValue(fileText, "ShowCurrentBoxHits", "True");
            string showCurrentTradeHits = GetConfigValue(fileText, "ShowCurrentTradeHits", "True");
            string showTotalTrades = GetConfigValue(fileText, "ShowTotalTrades", "True");
            string showWorstTrades = GetConfigValue(fileText, "ShowWorstTrades", "False");
            string showBestTrades = GetConfigValue(fileText, "ShowBestTrades", "False");
            string maxTradesCount = GetConfigValue(fileText, "MaxTradesCount", "3");

            BoxHitsFontFamily = new System.Windows.Media.FontFamily(boxHitsFont);
            BoxHitsForeground = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(boxHitsColor));
            BoxHitsSize = float.Parse(boxHitsSize);
            BoxHitsFontStyle = (FontStyle)(new FontStyleConverter()).ConvertFromString(boxHitsStyle);
            BoxHitsFontWeight = (FontWeight)(new FontWeightConverter()).ConvertFromString(boxHitsWeight);

            CurrentBoxFontFamily = new System.Windows.Media.FontFamily(currentBoxFont);
            CurrentBoxForeground = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(currentBoxColor));
            CurrentBoxSize = float.Parse(currentBoxSize);
            CurrentBoxFontStyle = (FontStyle)(new FontStyleConverter()).ConvertFromString(currentBoxStyle);
            CurrentBoxFontWeight = (FontWeight)(new FontWeightConverter()).ConvertFromString(currentBoxWeight);

            CurrentTradeFontFamily = new System.Windows.Media.FontFamily(currentTradeFont);
            CurrentTradeForeground = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(currentTradeColor));
            CurrentTradeSize = float.Parse(currentTradeSize);
            CurrentTradeFontStyle = (FontStyle)(new FontStyleConverter()).ConvertFromString(currentTradeStyle);
            CurrentTradeFontWeight = (FontWeight)(new FontWeightConverter()).ConvertFromString(currentTradeWeight);

            TotalTradesFontFamily = new System.Windows.Media.FontFamily(totalTradesFont);
            TotalTradesForeground = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(totalTradesColor));
            TotalTradesSize = float.Parse(totalTradesSize);
            TotalTradesFontStyle = (FontStyle)(new FontStyleConverter()).ConvertFromString(totalTradesStyle);
            TotalTradesFontWeight = (FontWeight)(new FontWeightConverter()).ConvertFromString(totalTradesWeight);

            BestTradesFontFamily = new System.Windows.Media.FontFamily(bestTradesFont);
            BestTradesForeground = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(bestTradesColor));
            BestTradesSize = float.Parse(bestTradesSize);
            BestTradesFontStyle = (FontStyle)(new FontStyleConverter()).ConvertFromString(bestTradesStyle);
            BestTradesFontWeight = (FontWeight)(new FontWeightConverter()).ConvertFromString(bestTradesWeight);

            WorstTradesFontFamily = new System.Windows.Media.FontFamily(worstTradesFont);
            WorstTradesForeground = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(worstTradesColor));
            WorstTradesSize = float.Parse(worstTradesSize);
            WorstTradesFontStyle = (FontStyle)(new FontStyleConverter()).ConvertFromString(worstTradesStyle);
            WorstTradesFontWeight = (FontWeight)(new FontWeightConverter()).ConvertFromString(worstTradesWeight);

            WeaponAveragesFontFamily = new System.Windows.Media.FontFamily(averagesFont);
            WeaponAveragesForeground = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(averagesColor));
            WeaponAveragesSize = float.Parse(averagesSize);
            WeaponAveragesFontStyle = (FontStyle)(new FontStyleConverter()).ConvertFromString(averagesStyle);
            WeaponAveragesFontWeight = (FontWeight)(new FontWeightConverter()).ConvertFromString(averagesWeight);

            TotalHeight = int.Parse(totalHeight);
            TotalWidth = int.Parse(totalWidth);
            AutoDisplay = bool.Parse(autoDisplay);
            ShowCurrentBoxHits = bool.Parse(showCurrentBoxHits);
            ShowCurrentTradeHits = bool.Parse(showCurrentTradeHits);
            ShowTotalTrades = bool.Parse(showTotalTrades);
            ShowWorstTrades = bool.Parse(showWorstTrades);
            ShowBestTrades = bool.Parse(showBestTrades);
            MaxTradesCount = int.Parse(maxTradesCount);

            LoadLinkConfig(fileText);
            LoadCycleConfig(fileText, currentBoxFont, currentBoxColor, currentBoxSize);

            ConfigLoaded = true;
        }

        // Window position: its own small file next to the exe, written
        // whenever the window stops moving and when it closes, and read
        // before the window first shows. It doesn't depend on
        // ApplicationConfig.txt loading, or on which folder the tracker was
        // started from (a shortcut can start it in another folder).
        private static string WindowPositionPath => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "WindowPosition.txt");
        private System.Windows.Threading.DispatcherTimer m_PositionSaveTimer;
        private bool m_PositionRestored;

        private void RestoreWindowPosition()
        {
            m_PositionRestored = true;
            try
            {
                if (!File.Exists(WindowPositionPath)) return;
                var parts = File.ReadAllText(WindowPositionPath).Trim().Split(',');
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                if (parts.Length < 2
                    || !double.TryParse(parts[0], System.Globalization.NumberStyles.Float, inv, out double left)
                    || !double.TryParse(parts[1], System.Globalization.NumberStyles.Float, inv, out double top))
                    return;
                double vl = SystemParameters.VirtualScreenLeft, vt = SystemParameters.VirtualScreenTop;
                double vr = vl + SystemParameters.VirtualScreenWidth, vb = vt + SystemParameters.VirtualScreenHeight;
                // At least a 100 x 40 corner must be on a screen to grab it
                // (a monitor may have been unplugged since).
                if (left + 100 > vr || left + 100 < vl || top < vt - 10 || top + 40 > vb) return;
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = left;
                Top = top;
            }
            catch { }
        }

        private void SaveWindowPosition()
        {
            // Only the window on screen saves (a hidden copy must never write its startup spot back).
            if (!m_PositionRestored || !IsLoaded || !IsVisible || double.IsNaN(Left) || double.IsNaN(Top) || WindowState != WindowState.Normal) return;
            try
            {
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                File.WriteAllText(WindowPositionPath, Math.Round(Left).ToString(inv) + "," + Math.Round(Top).ToString(inv));
            }
            catch { }
        }

        // Saved half a second after the window stops moving.
        private void WindowLocationChanged(object sender, EventArgs e)
        {
            if (!m_PositionRestored) return;
            if (m_PositionSaveTimer == null)
            {
                m_PositionSaveTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
                m_PositionSaveTimer.Tick += (o, a) => { m_PositionSaveTimer.Stop(); SaveWindowPosition(); };
            }
            m_PositionSaveTimer.Stop();
            m_PositionSaveTimer.Start();
        }

        private void SaveApplicationConfig()
        {
            if (!ConfigLoaded)
            {
                return;
            }
            try { WriteApplicationConfig(); } catch (Exception ex) { Console.WriteLine(ex); }
        }

        private void WriteApplicationConfig()
        {

            string createdFilepath = Path.Combine(Directory.GetCurrentDirectory(), "ApplicationConfig.txt");
            var toWrite = new StringWriter();

            toWrite.WriteLine("BoxHitsFont=" + BoxHitsFontFamily.Source);
            toWrite.WriteLine("BoxHitsColor=" + (BoxHitsForeground as System.Windows.Media.SolidColorBrush).Color.ToString());
            toWrite.WriteLine("BoxHitsSize=" + BoxHitsSize);
            toWrite.WriteLine("BoxHitsStyle=" + BoxHitsFontStyle);
            toWrite.WriteLine("BoxHitsWeight=" + BoxHitsFontWeight);

            toWrite.WriteLine("CurrentBoxFont=" + CurrentBoxFontFamily.Source);
            toWrite.WriteLine("CurrentBoxColor=" + (CurrentBoxForeground as System.Windows.Media.SolidColorBrush).Color.ToString());
            toWrite.WriteLine("CurrentBoxSize=" + CurrentBoxSize);
            toWrite.WriteLine("CurrentBoxStyle=" + CurrentBoxFontStyle);
            toWrite.WriteLine("CurrentBoxWeight=" + CurrentBoxFontWeight);

            toWrite.WriteLine("CurrentTradeFont=" + CurrentTradeFontFamily.Source);
            toWrite.WriteLine("CurrentTradeColor=" + (CurrentTradeForeground as System.Windows.Media.SolidColorBrush).Color.ToString());
            toWrite.WriteLine("CurrentTradeSize=" + CurrentTradeSize);
            toWrite.WriteLine("CurrentTradeStyle=" + CurrentTradeFontStyle);
            toWrite.WriteLine("CurrentTradeWeight=" + CurrentTradeFontWeight);

            toWrite.WriteLine("TotalTradesFont=" + TotalTradesFontFamily.Source);
            toWrite.WriteLine("TotalTradesColor=" + (TotalTradesForeground as System.Windows.Media.SolidColorBrush).Color.ToString());
            toWrite.WriteLine("TotalTradesSize=" + TotalTradesSize);
            toWrite.WriteLine("TotalTradesStyle=" + TotalTradesFontStyle);
            toWrite.WriteLine("TotalTradesWeight=" + TotalTradesFontWeight);

            toWrite.WriteLine("BestTradesFont=" + BestTradesFontFamily.Source);
            toWrite.WriteLine("BestTradesColor=" + (BestTradesForeground as System.Windows.Media.SolidColorBrush).Color.ToString());
            toWrite.WriteLine("BestTradesSize=" + BestTradesSize);
            toWrite.WriteLine("BestTradesStyle=" + BestTradesFontStyle);
            toWrite.WriteLine("BestTradesWeight=" + BestTradesFontWeight);

            toWrite.WriteLine("WorstTradesFont=" + WorstTradesFontFamily.Source);
            toWrite.WriteLine("WorstTradesColor=" + (WorstTradesForeground as System.Windows.Media.SolidColorBrush).Color.ToString());
            toWrite.WriteLine("WorstTradesSize=" + WorstTradesSize);
            toWrite.WriteLine("WorstTradesStyle=" + WorstTradesFontStyle);
            toWrite.WriteLine("WorstTradesWeight=" + WorstTradesFontWeight);

            toWrite.WriteLine("AveragesFont=" + WeaponAveragesFontFamily.Source);
            toWrite.WriteLine("AveragesColor=" + (WeaponAveragesForeground as System.Windows.Media.SolidColorBrush).Color.ToString());
            toWrite.WriteLine("AveragesSize=" + WeaponAveragesSize);
            toWrite.WriteLine("AveragesStyle=" + WeaponAveragesFontStyle);
            toWrite.WriteLine("AveragesWeight=" + WeaponAveragesFontWeight);

            toWrite.WriteLine("TotalHeight=" + TotalHeight);
            toWrite.WriteLine("TotalWidth=" + TotalWidth);
            toWrite.WriteLine("AutoDisplay=" + AutoDisplay);
            toWrite.WriteLine("ShowCurrentBoxHits=" + ShowCurrentBoxHits);
            toWrite.WriteLine("ShowCurrentTradeHits=" + ShowCurrentTradeHits);
            toWrite.WriteLine("ShowTotalTrades=" + ShowTotalTrades);
            toWrite.WriteLine("ShowWorstTrades=" + ShowWorstTrades);
            toWrite.WriteLine("ShowBestTrades=" + ShowBestTrades);
            toWrite.WriteLine("MaxTradesCount=" + MaxTradesCount);
            SaveLinkConfig(toWrite);
            SaveCycleConfig(toWrite);

            File.WriteAllText(createdFilepath, toWrite.ToString());
        }

        private void ShowCounting(object sender, RoutedEventArgs e)
        {
            if (countWeaponsWindow != null) return;

            var mapWeapons = GetWeaponsDictionary() ?? new Dictionary<int, string>();
            List<string> weapons = mapWeapons.Values.ToList();

            if (!BoxTracker.currentGame.MapsWithoutTeddyBears.Contains(SelectedMap))
            {
                weapons.Add("Teddy Bear");
            }

            countWeaponsWindow = new CountWeapons(weapons, m_WeaponsToNotCount, m_WeaponsToDisplay);
            countWeaponsWindow.ShowDialog();

            m_WeaponsToNotCount = countWeaponsWindow.WeaponsToNotCount.ToList();
            m_WeaponsToDisplay = countWeaponsWindow.WeaponsToDisplay.ToList();
            SaveWeaponsForMap();

            RefreshWeaponAverages();
            countWeaponsWindow = null;
        }

        private void ShowTrading(object sender, RoutedEventArgs e)
        {
            if (countWeaponsWindow != null) return;

            var mapWeapons = GetWeaponsDictionary() ?? new Dictionary<int, string>();
            List<string> weapons = mapWeapons.Values.ToList();

            tradeWeaponsWindow = new TradeWeapons(weapons, m_WeaponsBeingTraded);
            tradeWeaponsWindow.ShowDialog();

            m_WeaponsBeingTraded = tradeWeaponsWindow.WeaponsBeingTraded.ToList();
            SaveWeaponsForMap();
            tradeWeaponsWindow = null;
        }
    }
}