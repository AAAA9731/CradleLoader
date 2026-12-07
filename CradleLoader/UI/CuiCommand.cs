using System;
using System.Windows.Input;

namespace CradleLoader.UI
{
    /// <summary>
    /// A command bound to a button: runs on click; the button is locked (grayed out, clicks do nothing) while <see cref="CanExecute"/> is false.
    /// When the condition changes, call <see cref="RaiseCanExecuteChanged"/> and the button's locked state refreshes.
    /// </summary>
    public sealed class CuiCommand : ICommand
    {
        readonly Action execute;
        readonly Func<bool> canExecute;

        /// <summary>Creates a command from an execute action and an optional condition.</summary>
        /// <param name="execute">The action run on click; must not be <c>null</c>.</param>
        /// <param name="canExecute">When null, it can always execute.</param>
        public CuiCommand(Action execute, Func<bool> canExecute = null)
        {
            this.execute = execute ?? throw new ArgumentNullException(nameof(execute));
            this.canExecute = canExecute;
        }

        /// <summary>Whether it can execute may have changed; raised by <see cref="RaiseCanExecuteChanged"/>, and bound buttons refresh their locked state.</summary>
        public event EventHandler CanExecuteChanged;

        /// <summary>Whether it can execute now: always <c>true</c> without a condition, otherwise calls it.</summary>
        public bool CanExecute(object parameter) => canExecute == null || canExecute();

        /// <summary>Executes the command; does nothing if it cannot execute.</summary>
        public void Execute(object parameter)
        {
            if (CanExecute(parameter))
            {
                execute();
            }
        }

        /// <summary>Call when data the condition depends on changes; raises <see cref="CanExecuteChanged"/> so buttons refresh their locked state.</summary>
        public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>A <see cref="CuiCommand"/> with a parameter: every row of a list binds the same command, with the row's data item as the parameter.</summary>
    public sealed class CuiCommand<T> : ICommand
    {
        readonly Action<T> execute;
        readonly Func<T, bool> canExecute;

        /// <summary>Creates a command from an execute action with a parameter and an optional condition.</summary>
        /// <param name="execute">The action run on click; its parameter is the data item of the bound row. Must not be <c>null</c>.</param>
        /// <param name="canExecute">When null, it can always execute.</param>
        public CuiCommand(Action<T> execute, Func<T, bool> canExecute = null)
        {
            this.execute = execute ?? throw new ArgumentNullException(nameof(execute));
            this.canExecute = canExecute;
        }

        /// <summary>Whether it can execute may have changed; raised by <see cref="RaiseCanExecuteChanged"/>, and bound buttons refresh their locked state.</summary>
        public event EventHandler CanExecuteChanged;

        /// <summary>Whether it can execute now for the parameter. Returns false if the parameter is not a <typeparamref name="T"/>; a null parameter is valid only when <typeparamref name="T"/> is nullable.</summary>
        public bool CanExecute(object parameter) => TryCast(parameter, out T value) && (canExecute == null || canExecute(value));

        /// <summary>Executes the command; does nothing if it cannot execute.</summary>
        public void Execute(object parameter)
        {
            if (TryCast(parameter, out T value) && (canExecute == null || canExecute(value)))
            {
                execute(value);
            }
        }

        /// <summary>Call when data the condition depends on changes; raises <see cref="CanExecuteChanged"/> so buttons refresh their locked state.</summary>
        public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);

        static bool TryCast(object parameter, out T value)
        {
            if (parameter is T typed)
            {
                value = typed;
                return true;
            }

            value = default;
            return parameter == null && default(T) == null;
        }
    }
}
