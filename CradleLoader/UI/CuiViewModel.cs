using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace CradleLoader.UI
{
    /// <summary>
    /// Base class for CUI view models: assign properties with <see cref="Set{T}"/>, which raises <see cref="PropertyChanged"/> when the value changes, and bound controls update.
    /// Inheriting it is optional; bindings accept any object implementing <see cref="INotifyPropertyChanged"/>. Notifications must be raised on the main thread.
    /// </summary>
    public abstract class CuiViewModel : INotifyPropertyChanged
    {
        /// <summary>Raised when a property value changes; a null or empty property name means all properties may have changed.</summary>
        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>Assigns a value; does nothing and returns false when the new value equals the old one.</summary>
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

        /// <summary>Notifies that a property changed. A null or empty <paramref name="propertyName"/> means all properties may have changed.</summary>
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
