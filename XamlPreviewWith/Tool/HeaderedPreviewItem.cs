using System.Windows;

namespace XamlPreviewWith
{
  /// <summary>
  /// Associates a header with preview content.
  /// </summary>
  public class HeaderedPreviewItem
  {
    public HeaderedPreviewItem( string header, FrameworkElement previewContent )
    {
      Header = header;
      PreviewContent = previewContent;
    }

    public string Header { get; set; }
    public FrameworkElement PreviewContent { get; set; }
  }
}
