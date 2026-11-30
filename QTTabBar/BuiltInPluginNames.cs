//    This file is part of QTTabBar, a shell extension for Microsoft
//    Windows Explorer.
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

using System.Collections.Generic;

namespace QTTabBarLib {
    // Japanese names and descriptions of the plugins that come with QTTabBar, by type. Their
    // attributes are in English; these are shown when QTTabBar's language is Japanese.
    internal static class BuiltInPluginNames {
        private static readonly Dictionary<string, string[]> Japanese = new Dictionary<string, string[]> {
            { "QuizoPlugins.ActivateByMouseHover", new[] { "マウスを乗せてタブを切り替え", "マウスを乗せて止めたタブに切り替えます。待ち時間は最大 5 秒まで設定できます。" } },
            { "QuizoPlugins.CreateNewItem", new[] { "新しい項目を作成", "ショートカット キーで新しいフォルダーやテキスト ファイルを作ります。" } },
            { "QuizoPlugins.Memo", new[] { "フォルダー メモ", "フォルダーごとのメモを表示します。" } },
            { "QuizoPlugins.MigemoLoader", new[] { "Migemo ローダー", "QTTabBar の検索で Migemo（ローマ字で日本語を検索）を使えるようにします。バックグラウンドで動きます。" } },
            { "QuizoPlugins.CutButton", new[] { "切り取り", "選んだファイルを切り取ります。" } },
            { "QuizoPlugins.CopyButton", new[] { "コピー", "選んだファイルをコピーします。" } },
            { "QuizoPlugins.PasteButton", new[] { "貼り付け", "ファイルを貼り付けます。" } },
            { "QuizoPlugins.DeleteButton", new[] { "削除", "選んだファイルを削除します。" } },
            { "QuizoPlugins.CopyToButton", new[] { "フォルダーへコピー", "「フォルダーへコピー」のダイアログを開きます。" } },
            { "QuizoPlugins.MoveToButton", new[] { "フォルダーへ移動", "「フォルダーへ移動」のダイアログを開きます。" } },
            { "QuizoPlugins.UndoButton", new[] { "元に戻す", "直前のファイル操作を元に戻します。" } },
            { "QuizoPlugins.SendToParentButton", new[] { "親フォルダーへ送る", "選んだファイルを一つ上のフォルダーへ移動します。Ctrl キーを押していればコピーします。" } },
            { "QuizoPlugins.PropertiesButton", new[] { "プロパティ", "選んだファイルのプロパティを表示します。" } },
            { "QuizoPlugins.QTFolderTreeButton", new[] { "フォルダー ツリー", "フォルダー ツリーを表示または非表示にします。" } },
            { "Qwop.QTQuickButton", new[] { "クイック", "よく使うシステム ツールをすぐに開けるメニューです。" } },
            { "QuizoPlugins.ViewModeButton", new[] { "表示モード", "フォルダーの表示モードを切り替えます。" } },
            { "QuizoPlugins.QTWindowManager", new[] { "ウィンドウ マネージャー", "ウィンドウの大きさと位置を変え、起動時の大きさと位置を決めます。" } },
            { "QuizoPlugins.ShowStatusBar", new[] { "ステータス バーを表示", "ショートカット キーでステータス バーを表示または非表示にします。" } },
            { "QuizoPlugins.CloseRepeatButton", new[] { "重複したタブを閉じる", "ほかのタブと同じフォルダーを開いているタブを閉じます。" } },
            { "QuizoPlugins.SortButton", new[] { "タブを並べ替え", "タブを並べ替えます。" } },
            { "QuizoPlugins.Clock", new[] { "時計", "ボタン バーに時計を出します。祝日とニュースも表示でき、複数の画面に対応します。" } },
        };

        public static void Localize(string typeFullName, ref string name, ref string description) {
            string[] ja;
            if(typeFullName != null && QTUtility.IsJapanese && Japanese.TryGetValue(typeFullName, out ja)) {
                name = ja[0];
                description = ja[1];
            }
        }
    }
}
