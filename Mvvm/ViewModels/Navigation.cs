
namespace Sumarte.MotorStudio.Mvvm
{
    /// <summary>
    /// The class is used to manage the global navigation. 
    /// </summary>
    public class Navigation<T>
    {
        /// <summary>
        /// The current view model.
        /// </summary>
        private NavigableViewModel<T>? _currentViewModel;

        /// <summary>
        /// The stack is used to manage the all view MotorBench.
        /// </summary>
        private Stack<NavigableViewModel<T>> _stack = new Stack<NavigableViewModel<T>>();

        /// <summary>
        /// The action publisher that used to notify the current view model changed.
        /// </summary>
        public event Action? CurrentViewModelChanged;

        /// <summary>
        /// The current view model for the main view, which use navigation tool to navigating 
        /// between its children views.
        /// </summary>
        public NavigableViewModel<T>? CurrentViewModel
        {
            get => _currentViewModel;
        }

        /// <summary>
        /// Notify the listeners that the current view model has been changed.
        /// </summary>
        private void OnCurrentViewModelChanged()
        {
            CurrentViewModelChanged?.Invoke();
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="viewModel"></param>
        public void PushViewModel(NavigableViewModel<T> viewModel) 
        { 
            if (viewModel != null) 
            {
                if (_currentViewModel != null) 
                {
                    _stack.Push(_currentViewModel);
                }

                _currentViewModel = viewModel;
                OnCurrentViewModelChanged();
            }
        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="viewModel"></param>
        public void PopViewModel() 
        { 
            if (_stack.Count > 0) 
            {
                _currentViewModel?.Dispose();
                _currentViewModel = _stack.Pop();
                OnCurrentViewModelChanged();
            }
        }

        public void NavigateHome()
        {
            NavigableViewModel<T> vm;

            while (_stack.Count > 1)
            {
                vm = _stack.Pop();
                vm?.Dispose();
            }

            vm = _stack.Peek();
            if (vm  != _currentViewModel)
            {
                _currentViewModel?.Dispose();
            }
            _currentViewModel = vm;
            OnCurrentViewModelChanged();

        }

        /// <summary>
        /// 
        /// </summary>
        /// <param name="viewModel"></param>
        public void Navigate(NavigableViewModel<T> viewModel, bool home = false) 
        {
            _currentViewModel?.Dispose();
            _currentViewModel = viewModel;

            if (home)
            {
                while (_stack.Count > 0)
                {
                    NavigableViewModel<T>  vm = _stack.Pop();
                    vm?.Dispose();
                }

                _stack.Push(viewModel);
            }

            OnCurrentViewModelChanged();
        }
    }
}
