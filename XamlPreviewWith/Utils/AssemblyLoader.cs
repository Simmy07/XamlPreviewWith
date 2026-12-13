using Community.VisualStudio.Toolkit;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace ResourceDictionaryPreviewer
{
  public static class AssemblyLoaderHelper
  {
    private static readonly Dictionary<string, DateTime> _loadedTimestamps = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

    public static async Task EnsureProjectAssembliesLoadedAsync( string activeXamlFilePath )
    {
      // 1. Find which project in the solution owns the active XAML file
      var projects = await VS.Solutions.GetAllProjectsAsync();
      var ownerProject = projects.FirstOrDefault(p =>
            !string.IsNullOrEmpty(p.FullPath) &&
            activeXamlFilePath.StartsWith(Path.GetDirectoryName(p.FullPath) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));

      if ( ownerProject == null )
        return;

      // 2. Locate the net472 Debug output folder (contains both this project's DLL and referenced project DLLs)
      string projectDir = Path.GetDirectoryName(ownerProject.FullPath);
      string net472OutputDir = Path.Combine(projectDir, "bin", "Debug", "net472");

      if ( !Directory.Exists( net472OutputDir ) )
        return;

      // 3. Load all DLLs in that folder from memory bytes (so disk files are never locked during builds!)
      foreach ( string dllPath in Directory.GetFiles( net472OutputDir, "*.dll" ) )
      {
        string fileName = Path.GetFileName(dllPath);

        // Skip standard Microsoft/System runtime assemblies already loaded in VS
        if ( fileName.StartsWith( "System.", StringComparison.OrdinalIgnoreCase ) ||
            fileName.StartsWith( "Microsoft.", StringComparison.OrdinalIgnoreCase ) )
          continue;

        DateTime lastWrite = File.GetLastWriteTimeUtc(dllPath);
        if ( _loadedTimestamps.TryGetValue( dllPath, out DateTime loadedTime ) && loadedTime >= lastWrite )
          continue;

        byte[] rawBytes = File.ReadAllBytes(dllPath);
        Assembly.Load( rawBytes );
        _loadedTimestamps[ dllPath ] = lastWrite;
      }

    }


    /// <summary>
    /// Synchronously locates the owning .csproj, loads updated net472 DLLs from memory bytes,
    /// and returns the owning project's assembly name.
    /// </summary>
    public static string EnsureProjectAssembliesLoaded( string activeXamlFilePath )
    {
      if ( string.IsNullOrEmpty( activeXamlFilePath ) )
        return null;

      // 1. Walk up parent folders to find the owning .csproj file
      string dir = Path.GetDirectoryName(activeXamlFilePath);
      string csprojPath = null;

      while ( !string.IsNullOrEmpty( dir ) )
      {
        csprojPath = Directory.GetFiles( dir, "*.csproj" ).FirstOrDefault( );
        if ( csprojPath != null )
          break;

        dir = Path.GetDirectoryName( dir );
      }

      if ( csprojPath == null )
        return null;

      string projectDir = Path.GetDirectoryName(csprojPath);
      string ownerAssemblyName = Path.GetFileNameWithoutExtension(csprojPath);

      // 2. Check bin\Debug\net472 (contains both this project's DLL and referenced project DLLs)
      string net472OutputDir = Path.Combine(projectDir, "bin", "Debug", "net472");
      if ( !Directory.Exists( net472OutputDir ) )
        return ownerAssemblyName;

      // 3. Load any new or rebuilt DLLs from memory bytes (never locks files on disk)
      foreach ( string dllPath in Directory.GetFiles( net472OutputDir, "*.dll" ) )
      {
        string fileName = Path.GetFileName(dllPath);

        if ( fileName.StartsWith( "System.", StringComparison.OrdinalIgnoreCase ) ||
            fileName.StartsWith( "Microsoft.", StringComparison.OrdinalIgnoreCase ) )
          continue;

        DateTime lastWrite = File.GetLastWriteTimeUtc(dllPath);
        if ( _loadedTimestamps.TryGetValue( dllPath, out DateTime loadedTime ) && loadedTime >= lastWrite )
          continue;

        byte[] rawBytes = File.ReadAllBytes(dllPath);
        Assembly.Load( rawBytes );
        _loadedTimestamps[ dllPath ] = lastWrite;
      }

      return ownerAssemblyName;
    }
  }
  

}
