using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Markup;

namespace Sumarte.MotorStudio.Utilities
{
    [MarkupExtensionReturnType(typeof(string))]
    public class LangExtension : MarkupExtension
    {
        public string Key { get; set; }
        public object[] Args { get; set; }

        public LangExtension() { }
        public LangExtension(string key) { Key = key; }

        public override object ProvideValue(IServiceProvider serviceProvider)
        {
            string? text = Resources.Strings.ResourceManager.GetString(Key);
            System.Diagnostics.Debug.WriteLine(
                $"[Lang] Key={Key}, Culture={System.Threading.Thread.CurrentThread.CurrentUICulture.Name}, Text={text}");
            if (string.IsNullOrEmpty(text)) text = Key;
            if (Args != null) text = string.Format(text, Args);
            return text;
        }
    }
}
