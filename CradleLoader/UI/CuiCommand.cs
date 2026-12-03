using System;
using System.Windows.Input;

namespace CradleLoader.UI
{
    /// <summary>
    /// 绑在按钮上的命令：点击时执行；<see cref="CanExecute"/> 为 false 时按钮锁住（变灰、点了没反应）。
    /// 条件变了调用 <see cref="RaiseCanExecuteChanged"/>，按钮的锁定状态跟着刷新。
    /// </summary>
    public sealed class CuiCommand : ICommand
    {
        readonly Action execute;
        readonly Func<bool> canExecute;

        /// <param name="canExecute">为 null 时总能执行。</param>
        public CuiCommand(Action execute, Func<bool> canExecute = null)
        {
            this.execute = execute ?? throw new ArgumentNullException(nameof(execute));
            this.canExecute = canExecute;
        }

        public event EventHandler CanExecuteChanged;

        public bool CanExecute(object parameter) => canExecute == null || canExecute();

        /// <summary>不能执行时什么都不做。</summary>
        public void Execute(object parameter)
        {
            if (CanExecute(parameter))
            {
                execute();
            }
        }

        public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>带参数的 <see cref="CuiCommand"/>：列表里每一行绑同一个命令，参数是这一行的数据项。</summary>
    public sealed class CuiCommand<T> : ICommand
    {
        readonly Action<T> execute;
        readonly Func<T, bool> canExecute;

        /// <param name="canExecute">为 null 时总能执行。</param>
        public CuiCommand(Action<T> execute, Func<T, bool> canExecute = null)
        {
            this.execute = execute ?? throw new ArgumentNullException(nameof(execute));
            this.canExecute = canExecute;
        }

        public event EventHandler CanExecuteChanged;

        /// <summary>参数不是 <typeparamref name="T"/>（也不是 null）时返回 false。</summary>
        public bool CanExecute(object parameter) => TryCast(parameter, out T value) && (canExecute == null || canExecute(value));

        /// <summary>不能执行时什么都不做。</summary>
        public void Execute(object parameter)
        {
            if (TryCast(parameter, out T value) && (canExecute == null || canExecute(value)))
            {
                execute(value);
            }
        }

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
