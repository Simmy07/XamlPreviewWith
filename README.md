# Xaml PreviewWith

**Live design-time previews for WPF `ResourceDictionary` files inside Visual Studio — inspired by Avalonia's `<Design.PreviewWith>`.**

---

## 📖 The Story

Have you ever tried to design or tweak styles inside a WPF `ResourceDictionary`, only to discover that Visual Studio's XAML designer gives you nothing to look at?

You end up creating a dummy test app, wiring up your dictionaries, and hitting **Build & Run** over and over—waiting for the app to compile and launch just to see if a button padding or combo box template looks right.

I ran into this exact frustration while building custom WPF themes, so I decided to fix it! **Xaml PreviewWith** lets you define sample controls and theme palettes right inside your `ResourceDictionary` using a design-time markup block—rendering live, side-by-side previews directly in Visual Studio every time you save or build.

---

## ✨ Showcase

![Buttons with Light Theme](docs/buttons_light.png)
![Comboboxes with Dark Theme](docs/comboboxes_dark.png)

### Key Features
* **Zero Runtime Overhead:** Uses `mc:Ignorable` so preview markup is completely stripped at compile time.
* **Side-by-Side Theme Matrix:** Preview the exact same controls across Light, Dark, or high-contrast resource sets simultaneously.
* **Auto-Refresh:** Automatically updates when you save any `.xaml` file, switch tabs, or finish building your solution.
* **Full Resource Resolution:** Supports `{StaticResource}`, `{DynamicResource}`, custom `clr-namespace` controls, and nested `MergedDictionaries`.

---

## 📋 Prerequisites

* **Visual Studio 2026** with the **.NET desktop development** workload.
* **Standard WPF Controls:** Styling built-in WPF controls (`Button`, `ComboBox`, `TextBox`, etc.) works regardless of your project's target framework.
* **Custom Controls (`net472` required):** Rendering custom controls (`clr-namespace:...`) is only supported if the project containing those controls targets **`.NET Framework 4.7.2` (`net472`)** (or multi-targets `net472`, e.g., `<TargetFrameworks>net8.0-windows;net472</TargetFrameworks>`). Because **Xaml PreviewWith** reuses Visual Studio's native WPF rendering engine directly instead of spawning a separate external renderer process, custom assemblies must be loadable inside Visual Studio's `.NET Framework` host process.

---

## 🚀 Usage & XAML Examples

### 1. Basic Preview
Add the `xmlns:design="urn:wpf-preview"` namespace (marked `mc:Ignorable="design"`) to your `ResourceDictionary` and drop your sample controls inside `<design:PreviewWith>`:

```xml
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                    xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006"
                    xmlns:design="urn:wpf-preview"
                    mc:Ignorable="design">

    <!-- Your sample controls here -->
    <design:PreviewWith>
        <StackPanel Width="200">
            <Button Content="Primary Action" Margin="0,0,0,8" />
            <Button Content="Disabled" IsEnabled="False" />
        </StackPanel>
    </design:PreviewWith>

    <!-- Your styles and templates below -->
    <Style TargetType="Button">
        <Setter Property="Padding" Value="12,6" />
    </Style>

</ResourceDictionary>
```

---

### 2. Multi-Theme Preview (Light & Dark Side-by-Side)
Working on decoupled control styles that rely on external color palettes? Define multiple `<design:PreviewTheme>` blocks to render each theme side-by-side with custom backgrounds. You can specify dictionary paths either as a semicolon-separated `Source` attribute or as child `<design:Resource>` elements on separate lines:
```xml
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                    xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006"
                    xmlns:design="urn:wpf-preview"
                    mc:Ignorable="design">

    <design:PreviewWith>
        <!-- Light Theme Column (semicolon-separated) -->
        <design:PreviewTheme Title="Light" Background="#F0F0F0" Source="..\LightColors\SystemColors.xaml;..\LightColors\ComboBox.xaml" />

        <!-- Dark Theme Column (separate lines) -->
        <design:PreviewTheme Title="Dark" Background="#1E1E1E">
            <design:Resource Source="..\DarkColors\SystemColors.xaml" />
            <design:Resource Source="..\DarkColors\ComboBox.xaml" />
        </design:PreviewTheme>

        <!-- Controls rendered once per theme -->
        <StackPanel>
            <ComboBox Margin="0,0,0,8" Width="200" IsEditable="False" />
            <ComboBox Margin="0,0,0,8" Width="200" IsEditable="True" />
            <ComboBox Margin="0,0,0,8" Width="200" IsEditable="False"
                      Style="{DynamicResource {x:Static ToolBar.ComboBoxStyleKey}}" />
        </StackPanel>
    </design:PreviewWith>

    <!-- Your ComboBox ControlTemplate & Styles -->

</ResourceDictionary>
```

---

## 🛠️ Opening the Preview Window
1. Open Visual Studio and go to **View → Other Windows → Xaml PreviewWith**.
2. Open any `.xaml` `ResourceDictionary` containing a `<design:PreviewWith>` block.
3. Hit **Ctrl + S** (or **Build**) to see your changes render live.
