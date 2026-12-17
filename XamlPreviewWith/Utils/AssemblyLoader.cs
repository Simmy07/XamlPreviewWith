using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace XamlPreviewWith
{
  /// <summary>
  /// Provides assembly-loading utilities for projects associated with XAML files.
  /// </summary>
  /// <remarks>
  /// Loads rebuilt project assemblies from the <c>bin\Debug\net472</c> output directory for the project containing the active XAML file.
  /// </remarks>
  public static class AssemblyLoaderHelper
  {
    /// <summary>
    /// Stores the most recent load timestamp for each assembly name.
    /// </summary>
    /// <remarks>
    /// Assembly names are compared without regard to case.
    /// </remarks>
    private static readonly Dictionary<string, DateTime> _loadedTimestamps = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Locates the project associated with an XAML file and loads its rebuilt project assemblies.
    /// </summary>
    /// <remarks>
    /// Loads assemblies from bin\Debug\net472 by reading their DLL files into memory. System and Microsoft assemblies are excluded.
    /// </remarks>
    /// <param name="activeXamlFilePath">The full path of the active XAML file.</param>
    /// <returns>The owning project assembly name, or <see langword="null"/> when the file path or project cannot be identified.</returns>
    public static string EnsureProjectAssembliesLoaded( string activeXamlFilePath )
    {
      if ( string.IsNullOrEmpty( activeXamlFilePath ) )
      {
        return null;
      }

      // Walk up parent folders to find the owning .csproj file
      string dir = Path.GetDirectoryName(activeXamlFilePath);
      string csprojPath = null;

      while ( !string.IsNullOrEmpty( dir ) )
      {
        csprojPath = Directory.GetFiles( dir, "*.csproj" ).FirstOrDefault( );
        if ( csprojPath != null )
        {
          break;
        }

        dir = Path.GetDirectoryName( dir );
      }

      if ( csprojPath == null )
      {
        return null;
      }

      string projectDir = Path.GetDirectoryName(csprojPath);
      string ownerAssemblyName = Path.GetFileNameWithoutExtension(csprojPath);

      // Check bin\Debug\net472 (contains both this project's DLL and referenced project DLLs)
      string net472OutputDir = Path.Combine(projectDir, "bin", "Debug", "net472");
      if ( !Directory.Exists( net472OutputDir ) )
      {
        return ownerAssemblyName;
      }

      // Load any new or rebuilt DLLs from memory bytes (never locks files on disk)
      foreach ( string dllPath in Directory.GetFiles( net472OutputDir, "*.dll" ) )
      {
        string fileName = Path.GetFileName(dllPath);

        if ( fileName.StartsWith( "System.", StringComparison.OrdinalIgnoreCase ) || fileName.StartsWith( "Microsoft.", StringComparison.OrdinalIgnoreCase ) )
        {
          continue;
        }

        DateTime lastWrite = File.GetLastWriteTimeUtc(dllPath);
        if ( _loadedTimestamps.TryGetValue( dllPath, out DateTime loadedTime ) && loadedTime >= lastWrite )
        {
          continue;
        }

        byte[] rawBytes = File.ReadAllBytes(dllPath);
        Assembly.Load( rawBytes );
        _loadedTimestamps[ dllPath ] = lastWrite;
      }

      return ownerAssemblyName;
    }
  }
}
