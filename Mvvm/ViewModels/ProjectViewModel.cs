using Microsoft.Win32;
using Serilog;
using Sumarte.MotorStudio.Mvvm;
using Sumarte.Mvvm.Commands;
using Sumarte.Mvvm.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Xml.Serialization;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Sumarte.Mvvm.ViewModels
{
    /// <summary>
    /// The view model is used to manage the project related files.
    /// </summary>
    public abstract class ProjectViewModel<T> : ViewModel<T> where T : FileModel, new()
    {
        /// <summary>
        /// The maximum recent projects
        /// </summary>
        public const int MAX_RECENT_PROJECTS = 5;

        /// <summary>
        /// The model of the project view model.
        /// </summary>
        protected T _project = new T();

        /// <summary>
        /// The full path name of the file.
        /// </summary>
        protected string _fileName = "untitled.xml";

        /// <summary>
        /// The current project file.
        /// </summary>
        public T Project
        {
            get => _project;
            set
            {
                _project = value;
                OnPropertyChanged();
            }
        }


        public List<string> CarModels
        {
            get => _carModels;
            set
            {
                _carModels = value;
                OnPropertyChanged();
            }
        }


        /// <summary>
        /// The full file path name of the current file.
        /// </summary>
        public string FileName
        {
            get => _fileName;
            set
            {
                _fileName = value;
                OnPropertyChanged();
                UpdateRecentProject(_fileName);
                OnProjectUpdated();
            }
        }





        public static bool IsRun = false;

        public bool Cig26G2 = true;
        public bool Cig26G6 = false;
        private List<string> _carModels = CarModelCatalog.EnabledItems;
        private int _selectedCarModelIndex = -1;

        public int SelectedCarModelIndex
        {
            get => _selectedCarModelIndex;
            set
            {
                Task.Run(async () =>
                {
                    // 在线程池线程执行
                    var project = await Open(_carModels[value]);

                    // 回到 UI 线程设置属性
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        Project = project;
                        OnProjectUpdated();
                    });
                });

                _selectedCarModelIndex = value;
                OnPropertyChanged(nameof(SelectedCarModelIndex));
                OnPropertyChanged(nameof(IsSelectedCarModel));
            }
        }

        public bool IsSelectedCarModel
        {
            get => _selectedCarModelIndex >= 0 && _selectedCarModelIndex < _carModels.Count;
        }
        public EventHandler? OnFileLoadStart { get; set; }
        /// <summary>
        /// The recent open projects.
        /// </summary>
        public ObservableCollection<string> RecentProjects { get; set; } = new ObservableCollection<string>();

        /// <summary>
        /// The command is used to create a new instance with default template.
        /// </summary>
        public ICommand NewAction => new SyncCommand(async s =>
        {
            OnFileLoadStart?.Invoke(this, EventArgs.Empty);
            await Task.Delay(100);
            Project = new T();
            FileName = "untitle.xml";
            OnPropertyChanged(nameof(SaveAction));
            MessageBox.Show("The configuration file has been initialized. After completing the configuration, please click \"Save As\" to save the configuration file.", "Tip", MessageBoxButton.OK, MessageBoxImage.Information);
        });

        /// <summary>
        /// The command is used to open a project from the user selected file.
        /// </summary>
        public ICommand OpenAction => new AsyncCommand(async s =>
        {
            MessageBoxResult result;
            if (FileName != "untitled.xml")
            {
                result = MessageBox.Show("There is currently a configuration file, do you need to reload it.", "Warning", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (result != MessageBoxResult.Yes)
                    return;
            }
            OnFileLoadStart?.Invoke(this, EventArgs.Empty);
            await Task.Delay(100);
            // Create a dialog to user to choose a valid file.
            OpenFileDialog dialog = new OpenFileDialog();
            dialog.Filter = "XML file (*.xml)|*.xml|All Files (*.*)|*.*";
            dialog.Title = "Select XML file";
            dialog.Multiselect = false;

            // A valid file selected by the user.
            if (dialog.ShowDialog() == true)
            {

                T? file = await Open(dialog.FileName);

                // Check the file
                if (file != null)
                {
                    // Update the views.
                    Project = file;
                    FileName = dialog.FileName;
                    MessageBox.Show("The configuration file has been loaded successfully.", "Tip", MessageBoxButton.OK, MessageBoxImage.Information);
                }

            }
        });

        /// <summary>
        /// The command is used to open a recent file.
        /// </summary>
        public ICommand OpenRecentAction => new AsyncCommand(async p =>
        {

            //OnFileLoadStart?.Invoke(this, EventArgs.Empty);
            //await Task.Delay(100);
            //string? fileName = p as string;
            //fileName = null;
            //if (fileName != null&& File.Exists(fileName))
            //{
            //    T? file = await Open(fileName);

            //    // Check the file
            //    if (file != null)
            //    {
            //        // Update the views.
            //        Project = file;
            //        FileName = fileName;
            //        MessageBox.Show("The configuration file has been loaded successfully.", "Tip", MessageBoxButton.OK, MessageBoxImage.Information);
            //    }
            //}
            //else
            //{
            //    T? file = await Open(null);

            //    // Check the file
            //    if (file != null)
            //    {
            //        // Update the views.
            //        Project = file;
            //        FileName = "default configuration";
            //        MessageBox.Show("The configuration file has been loaded successfully.", "Tip", MessageBoxButton.OK, MessageBoxImage.Information);
            //    }
            //}
        });

        /// <summary>
        /// The command is used to save the project into the specific file.
        /// </summary>
        public ICommand SaveAction => new AsyncCommand(async s =>
        {
            bool result = true;

            // The file name is invalid, choose a new file.
            if (FileName == null || !File.Exists(FileName))
            {
                // Show a dialog to choose a valid file.
                SaveFileDialog dialog = new SaveFileDialog();
                dialog.Filter = "XML file (*.xml)|*.xml|All Files (*.*)|*.*";
                dialog.Title = "Select XML file";

                // A valid file selected
                if (dialog.ShowDialog() == true)
                {
                    FileName = dialog.FileName;
                }
            }

            // The file name is valid?
            if (FileName != null)
            {
                SaveProject();

                result = await Save(FileName);
                if (result)
                {
                    MessageBox.Show("The configuration file has been saved successfully.", "Tip", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("The configuration file has been saved failed.", "Tip", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        });

        /// <summary>
        /// The command is used to exit the application.
        /// </summary>
        public ICommand ExitAction => new SyncCommand(s =>
        {
            Application.Current.Shutdown();
        });

        /// <summary>
        /// The command is used to open the settings interface.
        /// </summary>
        public ICommand SettingAction => new SyncCommand(s =>
        {
            openSettingWindows();
        });
        /// <summary>
        /// The command is used to save the current project as a new file path.
        /// </summary>
        public ICommand SaveAsAction => new AsyncCommand(async s =>
        {
            bool result = true;

            // Show a dialog to choose a valid file.
            SaveFileDialog dialog = new SaveFileDialog();
            dialog.Filter = "XML file (*.xml)|*.xml|All Files (*.*)|*.*";
            dialog.Title = "Select XML file";

            // A valid file selected
            if (dialog.ShowDialog() == true)
            {
                FileName = dialog.FileName;
            }

            // The file name is valid?
            if (FileName != null)
            {
                SaveProject();

                // Create a task to save the file.xml
                result = await Save(FileName);
                if (result)
                {
                    MessageBox.Show("The configuration file has been saved successfully.", "Tip", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show("The configuration file has been saved failed.", "Tip", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        });

        /// <summary>
        /// The default constructor
        /// </summary>
        public ProjectViewModel() { }

        /// <summary>
        /// The method is used to load a project from the given file.
        /// </summary>
        /// <param name="fileName">The full path name of the project file.</param>
        /// <returns></returns>
        public static async Task<T?> Open(string? fileName)
        {
            //传入字符串为 26G2 或者 26J5 等等，表示加载内置xml字符串

            T? project = default(T);

            int idx = fileName.IndexOf('-');
            string result = idx >= 0 ? fileName[..idx] : fileName;

            //string? configValue = Sumarte.Mvvm.Properties.Settings.Default[$"Cfig{result}"]?.ToString();
            // 现在：从嵌入资源读
            string? configValue;
            try
            {
                configValue = EmbeddedConfigLoader.GetXml($"Cfig{result}");
            }
            catch (FileNotFoundException ex)
            {
                MessageBox.Show($"The configuration file is not found for {fileName}.\n{ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return project;
            }

            Exception? error = null;
            if (string.IsNullOrEmpty(configValue))
            {
                MessageBox.Show($"The configuration file is not found for {fileName}.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return project;
            }
            // Create a task to load the file with xml format.
            await Task.Run(() =>
            {
                string val = configValue;
                try
                {
                    XmlSerializer serializer = new XmlSerializer(typeof(T));

                    // fileName null，加载内置xml字符串
                    using var reader = new StringReader(val);
                    project = (T?)serializer.Deserialize(reader);

                    if (project != null)
                    {
                        project.BuildReferences();
                    }
                }
                catch (Exception ex)
                {
                    error = ex;
                    Log.Error(ex, "Failed to open the file {0}", fileName ?? "[built‑in default]");
                }
            });
            // UI弹窗放回主线程执行
            if (error != null)
            {
                MessageBox.Show($"The file is not valid:{error.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            return project;
        }

        /// <summary>
        /// The method is used to save the current project into a file
        /// </summary>
        /// <param name="fileName"></param>
        /// <returns></returns>
        public async Task<bool> Save(string fileName)
        {
            bool result = true;

            // Create a task to save the file.xml
            await Task.Run(() =>
            {
                try
                {
                    // XML file serializer
                    XmlSerializer serializer = new XmlSerializer(typeof(T));
                    using (var fileStream = new FileStream(fileName, FileMode.Create))
                    {
                        serializer.Serialize(fileStream, Project);
                    }
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Failed to save the file{0}", fileName);
                    result = false;
                }
            });

            return result;
        }

        /// <summary>
        /// The method is used to update recent project.
        /// </summary>
        /// <param name="fileName"></param>
        public void UpdateRecentProject(string fileName)
        {
            // Remove the file name if the file name is already contained.
            if (RecentProjects.Contains(fileName))
            {
                RecentProjects.Remove(fileName);
            }

            // Remove the oldest one if the size is great than 5.
            if (RecentProjects.Count > MAX_RECENT_PROJECTS)
            {
                RecentProjects.RemoveAt(MAX_RECENT_PROJECTS);
            }

            // Add a new one
            RecentProjects.Insert(0, fileName);

            // Serialize the recent project.
            SaveRecentProject();
        }

        /// <summary>
        /// The project file has been updated
        /// </summary>
        public virtual void OnProjectUpdated() { }

        /// <summary>
        /// Save the recent projects.
        /// </summary>
        public abstract void SaveRecentProject();

        /// <summary>
        /// Save the projects.
        /// </summary>
        public abstract void SaveProject();


        public abstract void openSettingWindows();
    }
}
