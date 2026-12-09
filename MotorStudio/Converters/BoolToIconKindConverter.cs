using MahApps.Metro.IconPacks;
using System;
using System.Globalization;
using System.Reflection;
using System.Windows.Data;

namespace Sumarte.MotorStudio.Converters
{
    public class BoolToIconKindConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool boolValue && targetType != null && targetType.IsEnum)
            {
                if (parameter is string paramString && !string.IsNullOrEmpty(paramString))
                {
                    var iconNames = paramString.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                    if (iconNames.Length >= 2)
                    {
                        // 选择 true 或 false 对应的字符串，并规范化（去除空格、转换为 TitleCase 以匹配枚举命名）
                        var selectedIconName = boolValue ? iconNames[0].Trim() : iconNames[1].Trim();
                        var normalizedName = CultureInfo.CurrentCulture.TextInfo.ToTitleCase(
                            selectedIconName.ToLowerInvariant().Replace(" ", ""));

                        // 使用反射尝试解析为目标枚举值，支持忽略大小写
                        try
                        {
                            if (Enum.TryParse(targetType, normalizedName, ignoreCase: true, out var kind))
                            {
                                return kind;
                            }
                        }
                        catch (ArgumentException)
                        {
                            // 忽略无效枚举解析异常
                        }
                    }
                }
            }

            // 回退到默认值（针对常见枚举的默认图标），并记录调试日志
            System.Diagnostics.Debug.WriteLine($"图标解析失败，回退到默认值: {parameter} (TargetType: {targetType?.Name})");
            if (targetType == typeof(PackIconCooliconsKind))
                return PackIconCooliconsKind.LinkHorizontal;
            else if (targetType == typeof(PackIconMaterialKind))
                return PackIconMaterialKind.None; // 或其他合适默认值
            // 可根据需要添加更多特定默认值
            return Enum.GetValues(targetType ?? typeof(PackIconCooliconsKind)).GetValue(0); // 通用回退：枚举的第一个值
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException(); // 若无需双向绑定，可忽略
        }
    }
}