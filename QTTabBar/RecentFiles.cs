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

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace QTTabBarLib {
    // The recent files list by kind of file, as 2048 kept programs apart from other files.
    // Each category (Config.Misc.FileCategories, lines like "Images: jpg, png, jxl") keeps up to
    // Config.Misc.FileHistoryCount files of its own, and so do the files of no category, so
    // opening many pictures no longer pushes the programs out. The menus show each category
    // as a submenu (MenuUtility.CreateRecentFilesItems).
    internal static class RecentFiles {
        internal sealed class Category {
            public string Name;
            public HashSet<string> Extensions;
        }

        // Config.Misc.FileCategories when the user has not set any.
        internal static string[] DefaultLines() {
            return QTUtility.IsJapanese
                    ? new[] {
                        "実行ファイル: exe",
                        "画像: jpg, jpeg, png, gif, bmp, webp, jxl, heic, avif, tif, tiff",
                        "音声: mp3, flac, opus, m4a, aac, wav, ogg, wma",
                        "動画: mp4, mkv, avi, mov, webm, wmv"
                    }
                    : new[] {
                        "Programs: exe",
                        "Images: jpg, jpeg, png, gif, bmp, webp, jxl, heic, avif, tif, tiff",
                        "Audio: mp3, flac, opus, m4a, aac, wav, ogg, wma",
                        "Video: mp4, mkv, avi, mov, webm, wmv"
                    };
        }

        internal static string[] Lines {
            get {
                string[] lines = Config.Misc.FileCategories;
                return lines ?? DefaultLines();
            }
        }

        // "Name: ext, ext" per line. Extensions may be separated by commas, semicolons or spaces
        // and may start with a dot; a line without a name or extensions is left out.
        internal static List<Category> Parse(IEnumerable<string> lines) {
            List<Category> ret = new List<Category>();
            if(lines == null) return ret;
            foreach(string raw in lines) {
                if(string.IsNullOrWhiteSpace(raw)) continue;
                string line = raw.Replace('：', ':');
                int colon = line.IndexOf(':');
                if(colon <= 0) continue;
                string name = line.Substring(0, colon).Trim();
                HashSet<string> exts = new HashSet<string>(
                        line.Substring(colon + 1)
                            .Split(new[] { ',', ';', ' ', '、', '\t' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(e => e.Trim().TrimStart('.').ToLowerInvariant())
                            .Where(e => e.Length > 0),
                        StringComparer.OrdinalIgnoreCase);
                if(name.Length == 0 || exts.Count == 0) continue;
                ret.Add(new Category { Name = name, Extensions = exts });
            }
            return ret;
        }

        internal static List<Category> Categories {
            get { return Parse(Lines); }
        }

        // Index of the path's category, or -1 for the files of no category.
        internal static int CategoryOf(string path, List<Category> categories) {
            string ext;
            try {
                ext = Path.GetExtension(path ?? "").TrimStart('.');
            }
            catch(ArgumentException) {
                return -1;
            }
            if(ext.Length == 0) return -1;
            for(int i = 0; i < categories.Count; i++) {
                if(categories[i].Extensions.Contains(ext)) return i;
            }
            return -1;
        }

        // The whole list holds every category's share.
        internal static int Capacity {
            get { return Math.Max(1, Config.Misc.FileHistoryCount) * (Categories.Count + 1); }
        }

        internal static void Add(string path) {
            if(string.IsNullOrEmpty(path)) return;
            StaticReg.ExecutedPathsList.MaxCapacity = Capacity;
            StaticReg.ExecutedPathsList.Add(path);
            Trim();
        }

        // Each category, and the files of none, keeps its newest FileHistoryCount files.
        internal static void Trim() {
            List<Category> categories = Categories;
            int limit = Math.Max(1, Config.Misc.FileHistoryCount);
            Dictionary<int, int> counts = new Dictionary<int, int>();
            List<string> toRemove = new List<string>();
            foreach(string path in StaticReg.ExecutedPathsList.Reverse()) {     // newest first
                int c = CategoryOf(path, categories);
                int n;
                counts.TryGetValue(c, out n);
                if(n >= limit) {
                    toRemove.Add(path);
                }
                else {
                    counts[c] = n + 1;
                }
            }
            foreach(string path in toRemove) {
                StaticReg.ExecutedPathsList.Remove(path);
            }
        }
    }
}
