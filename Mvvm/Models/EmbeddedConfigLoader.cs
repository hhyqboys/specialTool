using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace Sumarte.Mvvm.Models
{
    public static class EmbeddedConfigLoader
    {
        // 硬编码资源前缀（按实际打印的资源名）
        private const string ResourcePrefix = "Sumarte.Mvvm.Resources.Configs";
        private const string DefaultCulture = "zh-CN";

        public static string GetXml(string configKey)
        {
            var asm = Assembly.GetExecutingAssembly();
            string currentFolder = Thread.CurrentThread.CurrentUICulture.Name.Replace('-', '_');
            string defaultFolder = DefaultCulture.Replace('-', '_');

            // 尝试当前语言 → 默认语言
            string[] prefixes = new[]
            {
                $"Sumarte.Mvvm.Resources.Configs.{currentFolder}.{configKey}",
                $"Sumarte.Mvvm.Resources.Configs.{defaultFolder}.{configKey}",
            };

            foreach (string prefix in prefixes)
            {
                foreach (string name in asm.GetManifestResourceNames())
                {
                    if (!name.StartsWith(prefix, StringComparison.Ordinal) ||
                        !name.EndsWith(".xml", StringComparison.Ordinal))
                        continue;

                    // 边界检查：prefix 后面必须是 '-'（Cfig26G2-乾行健.xml）
                    // 或直接 '.'（兼容老的 Cfig26G2.xml），避免 Cfig26G2 误匹配到 Cfig26G26
                    char after = name[prefix.Length];
                    if (after != '-' && after != '.')
                        continue;

                    using var stream = asm.GetManifestResourceStream(name);
                    using var reader = new StreamReader(stream);
                    return reader.ReadToEnd();
                }
            }

            throw new FileNotFoundException($"配置未找到: {configKey}");
        }
    }
}
