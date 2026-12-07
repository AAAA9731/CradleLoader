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

        /// <summary>用执行动作和可选的判断条件创建命令。</summary>
        /// <param name="execute">点击时执行的动作，不能为 <c>null</c>。</param>
        /// <param name="canExecute">为 null 时总能执行。</param>
        public CuiCommand(Action execute, Func<bool> canExecute = null)
        {
            this.execute = execute ?? throw new ArgumentNullException(nameof(execute));
            this.canExecute = canExecute;
        }

        /// <summary>能否执行可能变了；由 <see cref="RaiseCanExecuteChanged"/> 触发，绑定的按钮据此刷新锁定状态。</summary>
        public event EventHandler CanExecuteChanged;

        /// <summary>现在能不能执行：没给判断条件时总是 <c>true</c>，否则调用它。</summary>
        public bool CanExecute(object parameter) => canExecute == null || canExecute();

        /// <summary>执行命令；不能执行时什么都不做。</summary>
        public void Execute(object parameter)
        {
            if (CanExecute(parameter))
            {
                execute();
            }
        }

        /// <summary>判断条件依赖的数据变了时调用，触发 <see cref="CanExecuteChanged"/>，让按钮刷新锁定状态。</summary>
        public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>带参数的 <see cref="CuiCommand"/>：列表里每一行绑同一个命令，参数是这一行的数据项。</summary>
    public sealed class CuiCommand<T> : ICommand
    {
        readonly Action<T> execute;
        readonly Func<T, bool> canExecute;

        /// <summary>用带参数的执行动作和可选的判断条件创建命令。</summary>
        /// <param name="execute">点击时执行的动作，参数是绑定这一行的数据项，不能为 <c>null</c>。</param>
        /// <param name="canExecute">为 null 时总能执行。</param>
        public CuiCommand(Action<T> execute, Func<T, bool> canExecute = null)
        {
            this.execute = execute ?? throw new ArgumentNullException(nameof(execute));
            this.canExecute = canExecute;
        }

        /// <summary>能否执行可能变了；由 <see cref="RaiseCanExecuteChanged"/> 触发，绑定的按钮据此刷新锁定状态。</summary>
        public event EventHandler CanExecuteChanged;

        /// <summary>按参数判断现在能不能执行。参数不是 <typeparamref name="T"/> 时返回 false；参数为 null 只在 <typeparamref name="T"/> 可为 null 时算合法。</summary>
        public bool CanExecute(object parameter) => TryCast(parameter, out T value) && (canExecute == null || canExecute(value));

        /// <summary>执行命令；不能执行时什么都不做。</summary>
        public void Execute(object parameter)
        {
            if (TryCast(parameter, out T value) && (canExecute == null || canExecute(value)))
            {
                execute(value);
            }
        }

        /// <summary>判断条件依赖的数据变了时调用，触发 <see cref="CanExecuteChanged"/>，让按钮刷新锁定状态。</summary>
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
