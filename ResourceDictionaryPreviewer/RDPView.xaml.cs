using Microsoft.VisualStudio.Shell;
using System.Windows.Controls;

namespace ResourceDictionaryPreviewer
{
  /// <summary>
  /// Interaction logic for ResourceDictionaryViewerControl.
  /// </summary>
  public partial class RDPView : UserControl
  {
    /// <summary>
    /// Initializes a new instance of the <see cref="RDPView"/> class.
    /// </summary>
    public RDPView( )
    {
      this.InitializeComponent( );
      this.DataContext = new RDPViewModel( );
    }
  }
}