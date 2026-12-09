using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace Sumarte.Mvvm.Models
{
    public static class CarModelCatalog
    {
        private const string ResourceBase = "Sumarte.Mvvm.Resources.Configs";
        private const string DefaultCulture = "zh-CN";

#if !DEBUG
        // ===== Release 白名单：把要发布的车型 key 写在这里 =====
        // 现在只发 26J5-飞亮智能，所以只列一个
        private static readonly HashSet<string> ReleaseKeys = new()
        {
            //"26G6",
            //"26B4",
            // "26G2",
            // "26G6",
            // "26G9",
            // "26H2",
             //"26H3",
             "26M6",
             //"26J5",
        };
#endif

        public static List<string> EnabledItems { get; } = BuildList();

        private static List<string> BuildList()
        {
            var all = Scan().OrderBy(x => x).ToList();

#if DEBUG
            return all;                       // Debug：全显示
#else
            // Release：只保留白名单里的
            return all.Where(x => ReleaseKeys.Contains(ExtractKey(x))).ToList();
#endif
        }

        // 从 "26J5-飞亮智能" 取出 "26J5"
        private static string ExtractKey(string item)
        {
            int idx = item.IndexOf('-');
            return idx >= 0 ? item[..idx] : item;
        }

        private static IEnumerable<string> Scan()
        {
            var asm = Assembly.GetExecutingAssembly();
            string currentFolder = Thread.CurrentThread.CurrentUICulture.Name.Replace('-', '_');
            string defaultFolder = DefaultCulture.Replace('-', '_');

            string[] prefixes = new[]
            {
                $"{ResourceBase}.{currentFolder}.Cfig"
            };

            var seen = new HashSet<string>();
            foreach (string name in asm.GetManifestResourceNames())
            {
                if (!name.EndsWith(".xml", StringComparison.Ordinal))
                    continue;

                foreach (string prefix in prefixes)
                {
                    if (!name.StartsWith(prefix, StringComparison.Ordinal))
                        continue;

                    string item = name.Substring(prefix.Length, name.Length - prefix.Length - 4);
                    if (seen.Add(item))
                        yield return item;
                    break;
                }
            }
        }
    }
}
