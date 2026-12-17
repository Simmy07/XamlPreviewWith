using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace XamlPreviewWith
{
  /// <summary>
  /// Provides a base implementation for objects that support property change notifications.
  /// </summary>
  public abstract class BindableBase : INotifyPropertyChanged
  {
    #region INotifyPropertyChanged Members

    /// <summary>
    /// Raised when a property on this object has a new value.
    /// </summary>
    public event PropertyChangedEventHandler PropertyChanged;

    /// <summary>
    /// Sets a property backing field and raises a property changed notification when the value changes.
    /// </summary>
    /// <remarks>The property name is supplied automatically from the calling member by <see
    /// cref="CallerMemberNameAttribute"/>.</remarks>
    /// <typeparam name="T">The type of the property.</typeparam>
    /// <param name="storage">The property backing field.</param>
    /// <param name="value">The new property value.</param>
    /// <param name="propertyName">The name of the property that changed.</param>
    /// <returns><see langword="true"/> when the value changed; otherwise, <see langword="false"/>.</returns>
    protected bool SetProperty<T>( ref T storage, T value, [CallerMemberName] string propertyName = null )
    {
      if ( Equals( storage, value ) )
      {
        return false;
      }

      storage = value;
      OnPropertyChanged( propertyName );
      return true;
    }

    /// <summary>
    /// Raises this object's PropertyChanged event.
    /// </summary>
    /// <param name="propertyName">The property that has a new value.</param>
    protected virtual void OnPropertyChanged( string propertyName )
    {
      VerifyPropertyName( propertyName );

      if ( PropertyChanged != null )
      {
        PropertyChanged( this, new PropertyChangedEventArgs( propertyName ) );
      }

      CommandManager.InvalidateRequerySuggested( );
    }

    /// <summary>
    /// Raises this object's PropertyChanged event.
    /// </summary>
    /// <param name="e">The property changed event arguments.</param>
    protected virtual void OnPropertyChanged( PropertyChangedEventArgs e )
    {
      if ( PropertyChanged != null )
      {
        PropertyChanged( this, e );
      }
    }

    #endregion // INotifyPropertyChanged Members

    #region Debugging Aides

    /// <summary>
    /// Verifies that a property name identifies a public, instance property on this object.
    /// </summary>
    /// <remarks>This method is compiled only in DEBUG builds.</remarks>
    /// <param name="propertyName">The name of the property to verify.</param>
    /// <exception cref="Exception">The property name is invalid and invalid property names are configured to throw exceptions.</exception>
    [Conditional( "DEBUG" )]
    [DebuggerStepThrough]
    public virtual void VerifyPropertyName( string propertyName )
    {
      // Verify that the property name matches a real,
      // public, instance property on this object.
      if ( TypeDescriptor.GetProperties( this )[ propertyName ] == null )
      {
        string msg = "Invalid property name: " + propertyName;

        if ( ThrowOnInvalidPropertyName )
        {
          throw new Exception( msg );
        }
        else
        {
          Debug.Fail( msg );
        }
      }
    }

    /// <summary>
    /// Returns whether an exception is thrown, or if a Debug.Fail() is used when an invalid property name is passed to the VerifyPropertyName method.
    /// The default value is false, but subclasses used by unit tests might override this property's getter to return true.
    /// </summary>
    protected virtual bool ThrowOnInvalidPropertyName { get; private set; }

    #endregion // Debugging Aides
  }
}