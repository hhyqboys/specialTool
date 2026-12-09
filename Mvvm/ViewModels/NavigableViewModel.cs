
namespace Sumarte.MotorStudio.Mvvm
{
    /// <summary>
    /// The view model base class. The base class supply a method to notify its
    /// property changed to the view. And a dispose method also be supplied to 
    /// release the resource.
    /// </summary>
    public class NavigableViewModel<T> : ViewModel<T>
    {
        /// <summary>
        /// The utility is used to navigate between the different view MotorBench and views.
        /// </summary>
        protected readonly Navigation<T> _navigation;

        /// <summary>
        /// The name of the view model. it will be showed on the window title.
        /// </summary>
        public virtual string? Name { get; set; }

        /// <summary>
        /// The default navigation is used to initialize the navigation field.
        /// </summary>
        /// <param name="navigation"></param>
        public NavigableViewModel(Navigation<T> navigation, string? name)
        {
            _navigation = navigation;
            Name = name;
        }
    }
}
