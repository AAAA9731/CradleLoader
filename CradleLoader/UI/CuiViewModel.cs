using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace CradleLoader.UI
{
    /// <summary>
    /// CUI 视图模型的基类：属性用 <see cref="Set{T}"/> 赋值，值变了就发 <see cref="PropertyChanged"/>，绑定的控件跟着更新。
    /// 不继承它也行，绑定认任何实现了 <see cref="INotifyPropertyChanged"/> 的对象。通知要在主线程发。
    /// </summary>
    public abstract class CuiViewModel : INotifyPropertyChanged
    {
        /// <summary>某个属性的值变了时触发；属性名为 null 或空串表示所有属性都可能变了。</summary>
        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>赋值；新值和旧值相等时什么都不做，返回 false。</summary>
        protected bool Set<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
            {
                return false;
            }

            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        /// <summary>通知某个属性变了。<paramref name="propertyName"/> 为 null 或空串表示所有属性都可能变了。</summary>
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
