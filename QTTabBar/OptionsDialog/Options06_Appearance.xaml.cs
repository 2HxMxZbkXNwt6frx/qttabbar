//    This file is part of QTTabBar, a shell extension for Microsoft
//    Windows Explorer.
//    Copyright (C) 2007-2021  Quizo, Paul Accisano
//
//    QTTabBar is free software: you can redistribute it and/or modify
//    it under the terms of the GNU General Public License as published by
//    the Free Software Foundation, either version 3 of the License, or
//    (at your option) any later version.
//
//    QTTabBar is distributed in the hope that it will be useful,
//    but WITHOUT ANY WARRANTY; without even the implied warranty of
//    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
//    GNU General Public License for more details.
//
//    You should have received a copy of the GNU General Public License
//    along with QTTabBar.  If not, see <http://www.gnu.org/licenses/>.


using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Color = System.Drawing.Color;
using Image = System.Windows.Controls.Image;
using Point = System.Windows.Point;
using Rectangle = System.Windows.Shapes.Rectangle;

namespace QTTabBarLib {
    internal partial class Options06_Appearance : OptionsDialogTab {

        public Options06_Appearance() {
            InitializeComponent();

            // Took me forever to figure out that this was necessary.  Why isn't this the default?!!
            // Bindings in context menus won't work without this.
            NameScope.SetNameScope(ctxTabTextColor, NameScope.GetNameScope(this));
            NameScope.SetNameScope(ctxShadowTextColor, NameScope.GetNameScope(this));

            // Config._Skin.TabTitleScroll order.
            bool ja = QTUtility.IsJapanese;
            if(ja) {
                SkinAutoColorChangeClose.Content = "配色固定";
                miToolBarTextColor.Header = "ツール バーの文字色";
            }
            lblTabTitleScroll.Content = ja ? "長いタイトル:" : "Long titles:";
            string[] scrollModes = ja
                    ? new[] { "省略する (…)", "マウスを乗せるとスクロール", "常にスクロール" }
                    : new[] { "Truncate (...)", "Scroll on mouse over", "Always scroll" };
            for(int i = 0; i < scrollModes.Length; i++) {
                ((ComboBoxItem)cmbTabTitleScroll.Items[i]).Content = scrollModes[i];
            }

            lblDesktopMenu.Content = ja ? "デスクトップ メニュー" : "Desktop menu";
            chkDesktopTitleImage.Content = ja ? "見出しの画像" : "Title image";
            lblDesktopOpacity.Content = ja ? "不透明度:" : "Opacity:";
            foreach(int percent in DesktopOpacities) {
                cmbDesktopOpacity.Items.Add(new ComboBoxItem { Content = percent + "%", Tag = percent * 255 / 100 });
            }
            // 2048 skin files carry their sizing margin in the name: "..._{1, 1, 1, 1}.png".
            System.ComponentModel.DependencyPropertyDescriptor dpdTitleImage =
                    System.ComponentModel.DependencyPropertyDescriptor.FromProperty(FileFolderEntryBox.SelectedPathProperty, typeof(FileFolderEntryBox));
            EventHandler onTitleImageChanged = (sender, e) => {
                        string path = ffbDesktopTitleImage.SelectedPath;
                        if(string.IsNullOrEmpty(path)) return;
                        chkDesktopTitleImage.IsChecked = true;
                        System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(
                                System.IO.Path.GetFileNameWithoutExtension(path), @"\{\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*\}");
                        if(m.Success) {
                            mcbDesktopTitleMargin.Value = new System.Windows.Forms.Padding(int.Parse(m.Groups[1].Value),
                                    int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value), int.Parse(m.Groups[4].Value));
                        }
                    };
            dpdTitleImage.AddValueChanged(ffbDesktopTitleImage, onTitleImageChanged);
            // The descriptor is cached statically; without this it keeps every closed dialog alive.
            Dispatcher.ShutdownStarted += (sender, e) => dpdTitleImage.RemoveValueChanged(ffbDesktopTitleImage, onTitleImageChanged);
        }

        private static readonly int[] DesktopOpacities = { 100, 95, 90, 85, 80, 70, 60 };

        public override void InitializeConfig() {
            // Everything else is done through bindings.
            LoadDesktopSkin();
        }

        // The desktop menu's settings live in WorkingConfig.desktop, not in the skin this page binds to.
        private void LoadDesktopSkin() {
            Config._Desktop desktop = WorkingConfig.desktop;
            string file = desktop.TitleImageFile ?? "";
            chkDesktopTitleImage.IsChecked = file.Length > 0;
            ffbDesktopTitleImage.SelectedPath = file;
            mcbDesktopTitleMargin.Value = desktop.TitleImageSizingMargin;
            int best = 0;
            for(int i = 1; i < cmbDesktopOpacity.Items.Count; i++) {
                if(Math.Abs((int)((ComboBoxItem)cmbDesktopOpacity.Items[i]).Tag - desktop.MenuOpacity)
                        < Math.Abs((int)((ComboBoxItem)cmbDesktopOpacity.Items[best]).Tag - desktop.MenuOpacity)) {
                    best = i;
                }
            }
            cmbDesktopOpacity.SelectedIndex = best;
        }

        private void CommitDesktopSkin() {
            Config._Desktop desktop = WorkingConfig.desktop;
            string file = chkDesktopTitleImage.IsChecked == true ? (ffbDesktopTitleImage.SelectedPath ?? "") : "";
            if(file.Length > 0 && file != desktop.TitleImageFile) {
                desktop.TitleBackground = true;     // the image is the title rows' background
            }
            desktop.TitleImageFile = file;
            desktop.TitleImageSizingMargin = mcbDesktopTitleMargin.Value;
            ComboBoxItem item = cmbDesktopOpacity.SelectedItem as ComboBoxItem;
            int opacity = item != null ? (int)item.Tag : desktop.MenuOpacity;
            // Keep a value set elsewhere (the importer, the menu) unless another percentage was picked.
            if(Math.Abs(opacity - desktop.MenuOpacity) > 3) desktop.MenuOpacity = opacity;
        }

        public override void ResetConfig() {
            Config._Desktop defaults = new Config._Desktop();
            WorkingConfig.desktop.TitleImageFile = defaults.TitleImageFile;
            WorkingConfig.desktop.TitleImageSizingMargin = defaults.TitleImageSizingMargin;
            WorkingConfig.desktop.MenuOpacity = defaults.MenuOpacity;
            LoadDesktopSkin();
            WorkingConfig.skin = new Config._Skin();
            // Fix an issue where resetting colors broke dark mode
            WorkingConfig.skin.SkinAutoColorChangeClose = false;
            Config.Skin.SkinAutoColorChangeClose = false;
            QTUtility2.log("reset SwitchNighMode");
            WorkingConfig.skin.SwitchNighMode( QTUtility.getNightMode() );
            DataContext = WorkingConfig.skin;
        }

        public static Color GetMenuItemColor(MenuItem item)
        {
            var rect = (Rectangle)item.Tag;
            ColorDialogEx cd = new ColorDialogEx { Color = (System.Drawing.Color)rect.Tag };
            return cd.Color;
        }
        public override void CommitConfig()
        {
            /*var oldSkin = new Config._Skin();
            var activeColor = GetMenuItemColor(miTabTextActiveColor);
            var inactiveColor = GetMenuItemColor(miTabTextInactiveColor);
            var hotColor = GetMenuItemColor(miTabTextHotColor);
            var barColor = GetMenuItemColor(miToolBarTextColor);
            if (
                !activeColor.Equals(oldSkin.TabTextActiveColor) ||
                !inactiveColor.Equals(oldSkin.TabShadInactiveColor) ||
                !hotColor.Equals(oldSkin.TabTextHotColor) ||
                !barColor.Equals(oldSkin.ToolBarTextColor) 
                )
            {
                Config.Skin.SkinAutoColorChangeClose = true;
                WorkingConfig.skin.SkinAutoColorChangeClose = true;
            }*/
            // Everything else is done through bindings.
            CommitDesktopSkin();
        }

        private void btnShadTextColor_OnChecked(object sender, RoutedEventArgs e) {
            var button = ((ToggleButton)sender);
            ContextMenu menu = button.ContextMenu;
            foreach(MenuItem mi in menu.Items) {
                mi.Icon = new Image { Source = ConvertToBitmapSource((Rectangle)mi.Tag) };
            }
            // Yeah, this is necessary even with the IsChecked <=> IsOpen binding.
            // Not sure why.
            menu.PlacementTarget = button;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
        }

        private void miColorMenuEntry_OnClick(object sender, RoutedEventArgs e) {
            var mi = (MenuItem)sender;
            var rect = (Rectangle)mi.Tag;
            ColorDialogEx cd = new ColorDialogEx { Color = (System.Drawing.Color)rect.Tag };
            if(System.Windows.Forms.DialogResult.OK == cd.ShowDialog()) {
                rect.Tag = cd.Color;
            }
        }

        private void btnRebarBGColorChoose_Click(object sender, RoutedEventArgs e) {
            ColorDialogEx cd = new ColorDialogEx { Color = WorkingConfig.skin.RebarColor };
            if(System.Windows.Forms.DialogResult.OK == cd.ShowDialog()) {
                ((Button)sender).Tag = cd.Color;
            }
        }
		

        private void btnImportSkin_Click(object sender, RoutedEventArgs e)
        {
            // Import skin.
            System.Windows.MessageBox.Show(QTUtility.IsJapanese ? "レジストリ ファイルをダブルクリックすると直接インポートできます" : "Double-click the registry file to import it directly");
        }

        private void btnExportSkin_Click(object sender, RoutedEventArgs e)
        {
            // Export skin.
            using (System.Windows.Forms.SaveFileDialog sf = new System.Windows.Forms.SaveFileDialog())
            {
                sf.Filter = "Registry file (*.reg)|*.reg";
                sf.RestoreDirectory = true;
                System.DateTime dt = System.DateTime.Now;
                sf.FileName = "QTTabBarSettingsSkin-" + dt.Year + "-" + dt.Month + "-" + dt.Day + ".reg";
                if (System.Windows.Forms.DialogResult.OK == sf.ShowDialog())
                {
                    RegFileWriter.Export(RegConst.Root_Config_Skin, sf.FileName);
                }
            }
        }




        // Draws a control to a bitmap
        private static BitmapSource ConvertToBitmapSource(UIElement element) {
            var target = new RenderTargetBitmap((int)(element.RenderSize.Width), (int)(element.RenderSize.Height), 96, 96, PixelFormats.Pbgra32);
            var brush = new VisualBrush(element);
            var visual = new DrawingVisual();
            var drawingContext = visual.RenderOpen();

            drawingContext.DrawRectangle(brush, null, new Rect(new Point(0, 0),
                new Point(element.RenderSize.Width, element.RenderSize.Height)));
            drawingContext.Close();
            target.Render(visual);
            return target;
        }
    }
}
