using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography.Xml;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Serialization;
using Microsoft.Win32;
using System.Text.RegularExpressions;
using Serilog;
using System.Windows;

namespace Sumarte.Ultilities
{
    public static class Tool
    {
 

        /// <summary>
        /// Enter a folder name and return the current software's location in the LocalApplication Data folder
        /// </summary>
        /// <param name="name"></param>
        /// <returns></returns>
        public static string GetLocalApplicationDataFile(string name)
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MotorBench_Team", name);
        }


        //// <summary>
        /// 验证邮箱
        /// </summary>
        /// <param name="source"></param>
        /// <returns></returns>
        public static bool IsEmail(string source)
        {
            return Regex.IsMatch(source, @"^\w+([-+.']\w+)*@\w+([-.]\w+)*\.\w+([-.]\w+)*$", RegexOptions.IgnoreCase);
        }


        /// <summary>
        /// 在UI线程安全显示弹窗消息
        /// </summary>
        /// <param name="message">弹窗内容</param>
        /// <param name="caption">弹窗标题（可选）</param>
        /// <param name="icon">消息图标（可选）</param>
        /// <returns>异步任务</returns>
        public static Task ShowMessageOnUIThread(string message, string caption = "提示", MessageBoxImage icon = MessageBoxImage.Information)
        {
            // 1. 防御性判断：Dispatcher 不可用则直接返回已完成任务
            if (Application.Current == null ||
                Application.Current.Dispatcher == null ||
                Application.Current.Dispatcher.HasShutdownStarted ||
                Application.Current.Dispatcher.HasShutdownFinished)
            {
                // 可选：记录日志，方便排查问题
                Log.Error($"Dispatcher 不可用，跳过弹窗显示：{message}");
                return Task.CompletedTask;
            }

            // 2. 获取主窗口作为弹窗父级，避免弹窗被遮挡
            Window mainWindow = Application.Current.MainWindow;

            // 3. 异步调用UI线程显示弹窗，避免阻塞调用方
            return Application.Current.Dispatcher.InvokeAsync(() =>
            {
                MessageBox.Show(mainWindow, message, caption, MessageBoxButton.OK, icon);
            }).Task;
        }


        /// <summary>
        /// To judge the current process architecture, if it is 64 -bit, return "X64", otherwise return "X86"
        /// </summary>
        /// <returns></returns>
        public static string GetProcessArchitecture()
        {
            return Environment.Is64BitProcess ? "x64" : "x86";
        }


        /// <summary>
        /// Return to the directory according to running exe address
        /// </summary>
        /// <returns></returns>
        public static string? GetEXEDirectory()
        {

            string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
            string? exeDirectory = Path.GetDirectoryName(exePath);

            return exeDirectory;
        }

        /// <summary>
        /// The method is used to get the path which name is specified by the given parameters.
        /// </summary>
        /// <param name="name"></param>
        /// <returns></returns>
        public static string? GetRegistryValue(string? name)
        {
            string? result = null;

            // Read the install folder
            if (Environment.Is64BitProcess)
            {
                string registryKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\MotorBenchTeam\MotorBench\";
                result = Registry.GetValue(registryKey, "root", null)?.ToString();
            }
            else
            {
                string registryKey = @"SOFTWARE\MotorBenchTeam\MotorBench\";
                result = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey(registryKey)?.GetValue("root")?.ToString();
            }

            // The application has been installed.
            if (result != null)
            {
                result += name ?? "";
            }

            return result;
        }

        /// <summary>
        /// 
        /// </summary>
        public enum JobName
        {
            ReadTirePressure,
            WriteTirePressure,
            ReadAirSuspension,
            WriteAirSuspension,
            ReadBatteryRepair,
            WriteBatteryRepair,
            ReadDtc,
            ClearDtc,
            ReadSignals,
            ScanAll,
            ScanObd,
            ReadConfig,
            WriteVhlConfig
        }
        public enum FunctionalMapping
        {

        }


        private static string? _licenseKey;

        [System.Reflection.Obfuscation(Feature = "Virtualization", Exclude = false)]
        public static string LicenseKey
        {
            get => !string.IsNullOrEmpty(_licenseKey) ? _licenseKey : "MIGJAoGBAKroYUDH5ljUWK0qp9nh//6pGT1Tuou84UVW14GwJLEpBsXxXf/WtXKHQ1nM/guPZHEe004niDhD9wO645GZJzYJu9jBTrrSlI0NdfB6xiw7WkuftddFwr4wh8e0YvScN3kBCfTnCR0bl7B5SJ8dxkQKv/NMKYFZpZpSv8M57pSBAgMBAAE=";
            set
            {
                _licenseKey = "MIGJAoGBAKroYUDH5ljUWK0qp9nh//6pGT1Tuou84UVW14GwJLEpBsXxXf/WtXKHQ1nM/guPZHEe004niDhD9wO645GZJzYJu9jBTrrSlI0NdfB6xiw7WkuftddFwr4wh8e0YvScN3kBCfTnCR0bl7B5SJ8dxkQKv/NMKYFZpZpSv8M57pSBAgMBAAE=";
            }
        }

        /// <summary>
        /// Make the property encrypted 
        /// </summary>
        [System.Reflection.Obfuscation(Feature = "Virtualization", Exclude = false)]
        public static byte[] KEY => Encoding.UTF8.GetBytes("NHWNjWbhFlgiba80R2bTwXG6+e8/gITa");

        /// <summary>
        /// Make the property encrypted.
        /// </summary>
        [System.Reflection.Obfuscation(Feature = "Virtualization", Exclude = false)]
        public static byte[] IV => Encoding.UTF8.GetBytes("1Qql/QfCH3CQUHSq");


        /// <summary>
        /// Decrypt XML using AES
        /// </summary>
        /// <param name="encryptedData"></param>
        /// <returns></returns>
        private static XmlDocument DecryptXml(byte[] encryptedData)
        {
            using (Aes aesAlg = Aes.Create())
            {
                aesAlg.Key = KEY;
                aesAlg.IV = IV;
                aesAlg.Mode = CipherMode.CBC;
                aesAlg.Padding = PaddingMode.PKCS7;
                using (MemoryStream msDecrypt = new MemoryStream(encryptedData))
                {
                    using (CryptoStream csDecrypt = new CryptoStream(msDecrypt, aesAlg.CreateDecryptor(), CryptoStreamMode.Read))
                    {
                        XmlDocument xmlDoc = new()
                        {
                            // Load an XML file into the XmlDocument object.
                            PreserveWhitespace = true
                        };
                        using (XmlTextReader xmlReader = new XmlTextReader(csDecrypt))
                        {
                            xmlDoc.Load(xmlReader);
                        }
                        return xmlDoc;
                    }
                }
            }
        }

        /// <summary>
        /// This method detects the license signature
        /// </summary>
        /// <param name="fileName"></param>
        /// <returns></returns>
        //[System.Reflection.Obfuscation(Feature = "Virtualization", Exclude = false)]
        public static bool CheckLicenseSignature(string fileName)
        {
            bool result = false;
            if (!string.IsNullOrWhiteSpace(fileName) && File.Exists(fileName))
            {
                try
                {
                    // Load the encrypted XML
                    byte[] encryptedXml = File.ReadAllBytes(fileName);
                    // Decrypt XML using AES
                    XmlDocument xmlDoc = DecryptXml(encryptedXml);
                    // Find the "Signature" node and create a new
                    // XmlNodeList object.
                    XmlNodeList nodeList = xmlDoc.GetElementsByTagName("Signature");
                    // Throw an exception if no signature was found.
                    if (nodeList.Count <= 0)
                    {
                        //Log.Error("Verification failed: No Signature was found in the document.");
                        return false;
                    }
                    // This example only supports one signature for
                    // the entire XML document.  Throw an exception
                    // if more than one signature was found.
                    if (nodeList.Count >= 2)
                    {
                        //Log.Error("Verification failed: More that one signature was found for the document.");
                        return false;
                    }
                    if (nodeList.Count == 1)
                    {
                         
                        XmlElement? xmlElement = nodeList[0] as XmlElement;

                        if (xmlElement != null)
                        {
                            using (RSACryptoServiceProvider rsa = new())
                            {
                                int length = LicenseKey.Length;

                                byte[] licenseKey = Convert.FromBase64String(LicenseKey);

                                rsa.ImportRSAPublicKey(licenseKey, out length);

                                //Create a new SignedXml object and pass it
                                // the XML document class.
                                SignedXml signedXml = new(xmlDoc);

                                signedXml.LoadXml(xmlElement);

                                // Check the signature and return the result.
                                result = signedXml.CheckSignature(rsa);
                            }
                        }
                    }
                }
                catch 
                {
                    return false;
                }
            }
            return result;
        }



        /// <summary>
        /// Deserialization method
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="xmlDoc"></param>
        /// <returns></returns>
        private static T? DeserializeXmlDocument<T>(XmlDocument xmlDoc)
        {
            using (var reader = new XmlNodeReader(xmlDoc))
            {
                XmlSerializer serializer = new XmlSerializer(typeof(T));
                return (T?)serializer.Deserialize(reader);
            }
        }


        /// <summary>
        /// This method counts arithmetic series series
        /// </summary>
        /// <param name="byteArrays"></param>
        /// <returns></returns>
        public static int CountSequences(List<byte[]> byteArrays)
        {
            if (byteArrays.Count < 3)
            {
                return 0;
            }

            // Define a comparator to compare byte arrays.
            var comparer = Comparer<byte[]>.Create((a, b) =>
            {
                for (int i = 0; i < a.Length; i++)
                {
                    if (a[i] != b[i])
                        return a[i] - b[i];
                }
                return 0;
            });

            // Sort the array
            byteArrays.Sort(comparer);

            int sequentialCount = 0;
            try
            {
                //Convert 3 bytes to Uint32
                List<UInt32> numbers = new List<UInt32>();
                foreach (var byteArray in byteArrays)
                {
                    if (byteArray.Count() == 2)
                    {
                        uint result = (UInt32)(byteArray[0] << 8 | byteArray[1]);
                        numbers.Add(result);
                    }
                    else
                    {
                        uint result = (uint)(byteArray[0] << 16 | byteArray[1] << 8 | byteArray[2]);
                        numbers.Add(result);
                    }
                }
                //Statistical Uint32 Number of collection arithmetic sequences
                var count = CountArithmeticSequences(numbers);
                if (count > 0)
                {
                    sequentialCount += count;
                }

            }
            catch (Exception ex)
            {
                Log.Error(ex, "Verfication faile");
                return 0;
            }
            
            return sequentialCount;
        }


        /// <summary>
        /// The method is statistical Uint32 Number of collection arithmetic sequences
        /// </summary>
        /// <param name="numbers"></param>
        /// <returns></returns>
        public static int CountArithmeticSequences(List<uint> numbers)
        {
            if (numbers == null || numbers.Count == 0)
                return 0;

            int count = 1; // At least one arithmetic sequence of length 1
            uint difference = 0;

            for (int i = 1; i < numbers.Count; i++)
            {
                if (i > 1 && numbers[i] - numbers[i - 1] == difference)
                {
                    // The current and previous numbers are part of the same arithmetic sequence
                    count++;
                }
                else
                {
                    // Start of a new arithmetic sequence or the difference changed
                    difference = numbers[i] - numbers[i - 1];
                }
            }
            //Contains the first arithmetic error
            if (count != 1)
            {
                count += 1;
            }
            return count;
        }


        public static string? FindLatestSpecialLog()
        {

            string logDirectory = GetLocalApplicationDataFile("log");

            // 确定日志文件的模式（如：special_logsYYYYMMDD.txt）
            string logPattern = "special_logs*.txt";

            // 获取所有符合条件的日志文件路径
            string[] logFiles = Directory.GetFiles(logDirectory, logPattern);

            if (logFiles.Length == 0)
            {
                return null; // 没有找到符合条件的日志文件
            }

            // 按照文件名中的日期进行排序（假设文件名格式为 special_logsYYYYMMDD.txt）
            var latestLogFile = logFiles
                .Select(file => new
                {
                    FilePath = file,
                    FileName = Path.GetFileName(file),
                    Date = ExtractDateFromFileName(Path.GetFileName(file)) // 提取日期
                })
                .OrderByDescending(file => file.Date) // 按日期降序排序
                .FirstOrDefault(); // 获取最新的日志文件

            // 返回最新的日志文件路径，如果没有找到则返回 null
            return latestLogFile?.FilePath;
        }

        // 从文件名中提取日期（假设文件名格式为 special_logsYYYYMMDD.txt）
        private static DateTime? ExtractDateFromFileName(string fileName)
        {
            // 假设文件名中日期部分位于文件名的 12 到 19 字符之间（即 YYYYMMDD 格式）
            string dateString = fileName.Substring(12, 8); // 获取 YYYYMMDD 部分
            if (DateTime.TryParseExact(dateString, "yyyyMMddHH", null, System.Globalization.DateTimeStyles.None, out DateTime date))
            {
                return date; // 成功解析日期
            }
            return null; // 如果解析失败则返回 null
        }
    }
}
