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
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using DialogResult = System.Windows.Forms.DialogResult;
using SaveFileDialog = System.Windows.Forms.SaveFileDialog;

namespace QTTabBarLib {
    internal partial class Options05_General : OptionsDialogTab {
        public Options05_General() {
            InitializeComponent();
            bool ja = QTUtility.IsJapanese;
            txtFileCategoriesHelp.Text = ja
                    ? "開いたファイルを種類ごとに分けて残します。1 行に 1 つ、「名前: 拡張子, 拡張子」の形で書きます。種類ごとに上の件数まで残り、メニューでは種類ごとのサブメニューになります。どれにも当たらないファイルはそのまま並びます。"
                    : "Recent files are kept by kind. One kind per line, as \"Name: ext, ext\". Each kind keeps the number above and gets a submenu; files of no kind are listed as they are.";
            btnFileCategoriesDefault.Content = ja ? "既定に戻す" : "Defaults";
        }

        public override void InitializeConfig() {
            btnRecentFilesClear.DataContext = btnRecentTabsClear.DataContext = new RecentButtonBinding();
            txtFileCategories.Text = string.Join(Environment.NewLine, WorkingConfig.misc.FileCategories ?? RecentFiles.DefaultLines());
        }

        private void btnFileCategoriesDefault_Click(object sender, RoutedEventArgs e) {
            txtFileCategories.Text = string.Join(Environment.NewLine, RecentFiles.DefaultLines());
        }

        public override void ResetConfig() {
            DataContext = WorkingConfig.misc = new Config._Misc();
            txtFileCategories.Text = string.Join(Environment.NewLine, RecentFiles.DefaultLines());
        }

        public override void CommitConfig() {
            // Everything else is done through bindings. Lines are kept as written, minus the
            // empty ones; RecentFiles.Parse skips any it cannot read.
            string[] lines = txtFileCategories.Text
                    .Split(new[] { "\r\n", "\n" }, StringSplitOptions.None)
                    .Select(l => l.Trim())
                    .Where(l => l.Length > 0)
                    .ToArray();
            WorkingConfig.misc.FileCategories = lines.SequenceEqual(RecentFiles.DefaultLines()) ? null : lines;
        }

        private void btnRecentFilesClear_Click(object sender, RoutedEventArgs e) {
            // TODO: sync
            var resp = MessageBox.Show(
                    QTUtility.TextResourcesDic["Options_Page05_General"][13],
                    QTUtility.TextResourcesDic["OptionsDialog"][3],
                    MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel);
            if(resp == MessageBoxResult.Cancel) return;
            StaticReg.ExecutedPathsList.Clear();
            btnRecentFilesClear.GetBindingExpression(IsEnabledProperty).UpdateTarget();
        }

        private void btnRecentTabsClear_Click(object sender, RoutedEventArgs e) {
            // TODO: sync
            var resp = MessageBox.Show(
                    QTUtility.TextResourcesDic["Options_Page05_General"][14],
                    QTUtility.TextResourcesDic["OptionsDialog"][3],
                    MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel);
            if(resp == MessageBoxResult.Cancel) return;
            StaticReg.ClosedTabHistoryList.Clear();
            btnRecentTabsClear.GetBindingExpression(IsEnabledProperty).UpdateTarget();
        }

        private void btnUpdateNow_Click(object sender, RoutedEventArgs e) {
            UpdateChecker.Check(true);
            btnUpdateNow.IsEnabled = false;
        }

        private void btnExport_Click(object sender, RoutedEventArgs e) {
            using(SaveFileDialog sf = new SaveFileDialog()) {
                // todo: localize?
                sf.Filter = "Registry file (*.reg)|*.reg";
                sf.RestoreDirectory = true;
                DateTime dt = DateTime.Now;
                sf.FileName = "QTTabBarSettings-" + dt.Year + "-" + dt.Month + "-" + dt.Day + ".reg";
                if(DialogResult.OK == sf.ShowDialog()) {
                    RegFileWriter.Export(RegConst.Root, sf.FileName);
                }
            }
        }


        private void EnableLog_Click(object sender, RoutedEventArgs e)
        {
            CheckBox enableLogBox = (CheckBox)e.Source;
            QTUtility2.ENABLE_LOGGER = enableLogBox.IsChecked.Value;
        }

        private void btnGC_Click(object sender, RoutedEventArgs e)
        {
            
            GC.Collect();
        }
        
        

        #region ---------- Binding Classes ----------
        // INotifyPropertyChanged is implemented automatically by Notify Property Weaver!
        #pragma  warning disable 0067 // "The event 'PropertyChanged' is never used"
        // ReSharper disable MemberCanBePrivate.Local
        // ReSharper disable UnusedMember.Local
        // ReSharper disable UnusedAutoPropertyAccessor.Local

        private class RecentButtonBinding {
            public bool HaveRecentTabs { get { return StaticReg.ClosedTabHistoryList.Count != 0; } }
            public bool HaveRecentFiles { get { return StaticReg.ExecutedPathsList.Count != 0; } }
        }

        #endregion
    }
}
