using System;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;

namespace DL2ItemSpawner
{
    /// <summary>
    /// Discord-inspired minimalist dark design system with Dying Light Blue (#00A8E8) accent.
    /// </summary>
    internal static class Theme
    {
        // Discord Dark surfaces
        public static readonly Brush BgRail = Freeze("#1E1F22");      // Deepest rail / header / inputs
        public static readonly Brush BgSidebar = Freeze("#2B2D31");   // Sidebars & right inspector
        public static readonly Brush BgMain = Freeze("#313338");      // Primary workspace / list
        public static readonly Brush BgHover = Freeze("#35373C");
        public static readonly Brush BgSelected = Freeze("#404249");
        public static readonly Brush Divider = Freeze("#3F4147");

        // Dying Light Blue accent
        public static readonly Brush Accent = Freeze("#00A8E8");
        public static readonly Brush AccentHover = Freeze("#23B8F2");
        public static readonly Brush AccentPressed = Freeze("#008EC7");
        public static readonly Brush AccentSoft = Freeze("#173342");

        // Discord Text tokens
        public static readonly Brush TextPrimary = Freeze("#F2F3F5");
        public static readonly Brush TextSecondary = Freeze("#B5BAC1");
        public static readonly Brush TextMuted = Freeze("#949BA4");

        // Discord Status tokens
        public static readonly Brush StatusGreen = Freeze("#23A55A");
        public static readonly Brush StatusGreenBg = Freeze("#183024");
        public static readonly Brush StatusRed = Freeze("#F23F43");
        public static readonly Brush StatusRedBg = Freeze("#381D20");
        public static readonly Brush StatusAmber = Freeze("#F0B232");
        public static readonly Brush StatusAmberBg = Freeze("#362B16");

        // Rarity tokens
        public static readonly Brush RarityExotic = Freeze("#FF5A6A");
        public static readonly Brush RarityExoticBg = Freeze("#3B1D24");
        public static readonly Brush RarityLegendary = Freeze("#F0B232");
        public static readonly Brush RarityLegendaryBg = Freeze("#382C16");
        public static readonly Brush RarityArtifact = Freeze("#FF9F1C");
        public static readonly Brush RarityArtifactBg = Freeze("#382514");
        public static readonly Brush RarityUnique = Freeze("#B388FF");
        public static readonly Brush RarityUniqueBg = Freeze("#291F3D");
        public static readonly Brush RarityRare = Freeze("#4EA8DE");
        public static readonly Brush RarityRareBg = Freeze("#192E3E");
        public static readonly Brush RarityUncommon = Freeze("#23A55A");
        public static readonly Brush RarityUncommonBg = Freeze("#163024");
        public static readonly Brush RarityCommon = Freeze("#B5BAC1");
        public static readonly Brush RarityCommonBg = Freeze("#2B2D31");

        public static Brush GetRarityBrush(ItemRarity rarity)
        {
            switch (rarity)
            {
                case ItemRarity.Exotic: return RarityExotic;
                case ItemRarity.Legendary: return RarityLegendary;
                case ItemRarity.Artifact: return RarityArtifact;
                case ItemRarity.Unique: return RarityUnique;
                case ItemRarity.Rare: return RarityRare;
                case ItemRarity.Uncommon: return RarityUncommon;
                case ItemRarity.Common: return RarityCommon;
                default: return TextMuted;
            }
        }

        public static Brush GetRarityBgBrush(ItemRarity rarity)
        {
            switch (rarity)
            {
                case ItemRarity.Exotic: return RarityExoticBg;
                case ItemRarity.Legendary: return RarityLegendaryBg;
                case ItemRarity.Artifact: return RarityArtifactBg;
                case ItemRarity.Unique: return RarityUniqueBg;
                case ItemRarity.Rare: return RarityRareBg;
                case ItemRarity.Uncommon: return RarityUncommonBg;
                case ItemRarity.Common: return RarityCommonBg;
                default: return BgSidebar;
            }
        }

        public static Brush GetCategoryBrush(string category)
        {
            switch (category)
            {
                case "Weapons": return Accent;
                case "Firearms": return Freeze("#FF6B6B");
                case "Craftplans": return Freeze("#4EA8DE");
                case "Throwables": return Freeze("#FF9F1C");
                case "Ammo & Bullets": return Freeze("#F0B232");
                case "Potions & Boosters": return Freeze("#23A55A");
                case "Mods & Charms": return Freeze("#B388FF");
                case "Outfits & Gear": return Freeze("#56CFE1");
                case "Collectables": return Freeze("#B5BAC1");
                case "Valuables": return Freeze("#F0B232");
                case "Quest & Events": return Freeze("#FF758F");
                case "Tower Raid": return Freeze("#9B72CF");
                default: return TextSecondary;
            }
        }

        private static Brush Freeze(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            b.Freeze();
            return b;
        }

        public static ResourceDictionary CreateResourceDictionary()
        {
            const string xaml = @"
<ResourceDictionary xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
                    xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">

  <SolidColorBrush x:Key=""BgRail"" Color=""#1E1F22""/>
  <SolidColorBrush x:Key=""BgSidebar"" Color=""#2B2D31""/>
  <SolidColorBrush x:Key=""BgMain"" Color=""#313338""/>
  <SolidColorBrush x:Key=""BgHover"" Color=""#35373C""/>
  <SolidColorBrush x:Key=""BgSelected"" Color=""#404249""/>
  <SolidColorBrush x:Key=""Divider"" Color=""#3F4147""/>
  <SolidColorBrush x:Key=""Accent"" Color=""#00A8E8""/>
  <SolidColorBrush x:Key=""AccentHover"" Color=""#23B8F2""/>
  <SolidColorBrush x:Key=""AccentPressed"" Color=""#008EC7""/>
  <SolidColorBrush x:Key=""TextPrimary"" Color=""#F2F3F5""/>
  <SolidColorBrush x:Key=""TextSecondary"" Color=""#B5BAC1""/>
  <SolidColorBrush x:Key=""TextMuted"" Color=""#949BA4""/>

  <!-- ScrollBar -->
  <Style x:Key=""DarkScrollThumb"" TargetType=""Thumb"">
    <Setter Property=""SnapsToDevicePixels"" Value=""True""/>
    <Setter Property=""OverridesDefaultStyle"" Value=""True""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""Thumb"">
          <Border CornerRadius=""3"" Background=""#4E5058"" Margin=""1,2""/>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType=""ScrollBar"">
    <Setter Property=""OverridesDefaultStyle"" Value=""True""/>
    <Setter Property=""Background"" Value=""Transparent""/>
    <Setter Property=""Width"" Value=""8""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""ScrollBar"">
          <Grid Background=""Transparent"">
            <Track x:Name=""PART_Track"" IsDirectionReversed=""True"">
              <Track.Thumb>
                <Thumb Style=""{StaticResource DarkScrollThumb}""/>
              </Track.Thumb>
            </Track>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
    <Style.Triggers>
      <Trigger Property=""Orientation"" Value=""Horizontal"">
        <Setter Property=""Height"" Value=""8""/>
        <Setter Property=""Width"" Value=""Auto""/>
      </Trigger>
    </Style.Triggers>
  </Style>

  <!-- Discord Primary Button -->
  <Style x:Key=""PrimaryButton"" TargetType=""Button"">
    <Setter Property=""Background"" Value=""{StaticResource Accent}""/>
    <Setter Property=""Foreground"" Value=""#FFFFFF""/>
    <Setter Property=""FontWeight"" Value=""SemiBold""/>
    <Setter Property=""FontSize"" Value=""13.5""/>
    <Setter Property=""BorderThickness"" Value=""0""/>
    <Setter Property=""Cursor"" Value=""Hand""/>
    <Setter Property=""Padding"" Value=""16,9""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""Button"">
          <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" CornerRadius=""4"" Padding=""{TemplateBinding Padding}"">
            <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsMouseOver"" Value=""True"">
              <Setter TargetName=""bd"" Property=""Background"" Value=""{StaticResource AccentHover}""/>
            </Trigger>
            <Trigger Property=""IsPressed"" Value=""True"">
              <Setter TargetName=""bd"" Property=""Background"" Value=""{StaticResource AccentPressed}""/>
            </Trigger>
            <Trigger Property=""IsEnabled"" Value=""False"">
              <Setter TargetName=""bd"" Property=""Opacity"" Value=""0.45""/>
              <Setter Property=""Cursor"" Value=""Arrow""/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Discord Secondary Button -->
  <Style x:Key=""SecondaryButton"" TargetType=""Button"">
    <Setter Property=""Background"" Value=""#4E5058""/>
    <Setter Property=""Foreground"" Value=""{StaticResource TextPrimary}""/>
    <Setter Property=""FontWeight"" Value=""Medium""/>
    <Setter Property=""FontSize"" Value=""12""/>
    <Setter Property=""BorderThickness"" Value=""0""/>
    <Setter Property=""Cursor"" Value=""Hand""/>
    <Setter Property=""Padding"" Value=""11,6""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""Button"">
          <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" CornerRadius=""4"" Padding=""{TemplateBinding Padding}"">
            <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsMouseOver"" Value=""True"">
              <Setter TargetName=""bd"" Property=""Background"" Value=""#6D6F78""/>
            </Trigger>
            <Trigger Property=""IsPressed"" Value=""True"">
              <Setter TargetName=""bd"" Property=""Background"" Value=""#80848E""/>
            </Trigger>
            <Trigger Property=""IsEnabled"" Value=""False"">
              <Setter TargetName=""bd"" Property=""Opacity"" Value=""0.4""/>
              <Setter Property=""Cursor"" Value=""Arrow""/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Ghost / Subtle Chip Button -->
  <Style x:Key=""GhostButton"" TargetType=""Button"">
    <Setter Property=""Background"" Value=""Transparent""/>
    <Setter Property=""Foreground"" Value=""{StaticResource TextSecondary}""/>
    <Setter Property=""FontWeight"" Value=""Medium""/>
    <Setter Property=""FontSize"" Value=""11.5""/>
    <Setter Property=""BorderThickness"" Value=""0""/>
    <Setter Property=""Cursor"" Value=""Hand""/>
    <Setter Property=""Padding"" Value=""9,4""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""Button"">
          <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" CornerRadius=""4"" Padding=""{TemplateBinding Padding}"">
            <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsMouseOver"" Value=""True"">
              <Setter TargetName=""bd"" Property=""Background"" Value=""{StaticResource BgHover}""/>
              <Setter Property=""Foreground"" Value=""{StaticResource TextPrimary}""/>
            </Trigger>
            <Trigger Property=""IsEnabled"" Value=""False"">
              <Setter Property=""Opacity"" Value=""0.38""/>
              <Setter Property=""Cursor"" Value=""Arrow""/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Discord Dark TextBox -->
  <Style TargetType=""TextBox"">
    <Setter Property=""Background"" Value=""{StaticResource BgRail}""/>
    <Setter Property=""Foreground"" Value=""{StaticResource TextPrimary}""/>
    <Setter Property=""CaretBrush"" Value=""{StaticResource Accent}""/>
    <Setter Property=""SelectionBrush"" Value=""#6600A8E8""/>
    <Setter Property=""BorderThickness"" Value=""0""/>
    <Setter Property=""Padding"" Value=""10,0""/>
    <Setter Property=""FontSize"" Value=""13""/>
    <Setter Property=""VerticalContentAlignment"" Value=""Center""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""TextBox"">
          <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" CornerRadius=""4"">
            <ScrollViewer x:Name=""PART_ContentHost"" Margin=""{TemplateBinding Padding}"" VerticalAlignment=""{TemplateBinding VerticalContentAlignment}""/>
          </Border>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Discord Dark ListBoxItem -->
  <Style x:Key=""DarkListItem"" TargetType=""ListBoxItem"">
    <Setter Property=""Foreground"" Value=""{StaticResource TextSecondary}""/>
    <Setter Property=""Background"" Value=""Transparent""/>
    <Setter Property=""Padding"" Value=""8,6""/>
    <Setter Property=""Margin"" Value=""4,1""/>
    <Setter Property=""BorderThickness"" Value=""0""/>
    <Setter Property=""HorizontalContentAlignment"" Value=""Stretch""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""ListBoxItem"">
          <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" CornerRadius=""4"" Padding=""{TemplateBinding Padding}"">
            <ContentPresenter/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsMouseOver"" Value=""True"">
              <Setter TargetName=""bd"" Property=""Background"" Value=""{StaticResource BgHover}""/>
              <Setter Property=""Foreground"" Value=""{StaticResource TextPrimary}""/>
            </Trigger>
            <Trigger Property=""IsSelected"" Value=""True"">
              <Setter TargetName=""bd"" Property=""Background"" Value=""{StaticResource BgSelected}""/>
              <Setter Property=""Foreground"" Value=""{StaticResource TextPrimary}""/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Dark ComboBox (works cleanly with string/object ItemsSource) -->
  <ControlTemplate x:Key=""DarkComboToggle"" TargetType=""ToggleButton"">
    <Grid>
      <Grid.ColumnDefinitions>
        <ColumnDefinition/>
        <ColumnDefinition Width=""24""/>
      </Grid.ColumnDefinitions>
      <Border x:Name=""Border"" Grid.ColumnSpan=""2"" CornerRadius=""4"" Background=""#1E1F22"" BorderBrush=""#3F4147"" BorderThickness=""1""/>
      <Path x:Name=""Arrow"" Grid.Column=""1"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" Data=""M 0 0 L 4 4 L 8 0 Z"" Fill=""#B5BAC1""/>
    </Grid>
    <ControlTemplate.Triggers>
      <Trigger Property=""IsMouseOver"" Value=""True"">
        <Setter TargetName=""Border"" Property=""Background"" Value=""#25272B""/>
        <Setter TargetName=""Arrow"" Property=""Fill"" Value=""#F2F3F5""/>
      </Trigger>
      <Trigger Property=""IsChecked"" Value=""True"">
        <Setter TargetName=""Border"" Property=""BorderBrush"" Value=""#00A8E8""/>
      </Trigger>
    </ControlTemplate.Triggers>
  </ControlTemplate>

  <Style TargetType=""ComboBoxItem"">
    <Setter Property=""Foreground"" Value=""#DBDEE1""/>
    <Setter Property=""Background"" Value=""Transparent""/>
    <Setter Property=""Padding"" Value=""10,6""/>
    <Setter Property=""FontSize"" Value=""12.5""/>
    <Setter Property=""Cursor"" Value=""Hand""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""ComboBoxItem"">
          <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" Padding=""{TemplateBinding Padding}"" CornerRadius=""3"" Margin=""3,1"">
            <ContentPresenter TextBlock.Foreground=""{TemplateBinding Foreground}""/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsHighlighted"" Value=""True"">
              <Setter TargetName=""bd"" Property=""Background"" Value=""#35373C""/>
              <Setter Property=""Foreground"" Value=""#FFFFFF""/>
            </Trigger>
            <Trigger Property=""IsSelected"" Value=""True"">
              <Setter TargetName=""bd"" Property=""Background"" Value=""#404249""/>
              <Setter Property=""Foreground"" Value=""#FFFFFF""/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType=""ComboBox"">
    <Setter Property=""Foreground"" Value=""#F2F3F5""/>
    <Setter Property=""Background"" Value=""#1E1F22""/>
    <Setter Property=""FontSize"" Value=""12.5""/>
    <Setter Property=""Height"" Value=""34""/>
    <Setter Property=""Cursor"" Value=""Hand""/>
    <Setter Property=""SnapsToDevicePixels"" Value=""True""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""ComboBox"">
          <Grid>
            <ToggleButton x:Name=""ToggleButton""
                          Template=""{StaticResource DarkComboToggle}""
                          Focusable=""False""
                          IsChecked=""{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}""
                          ClickMode=""Press""/>
            <TextBlock Text=""{TemplateBinding SelectionBoxItem}""
                       Foreground=""#F2F3F5""
                       FontSize=""12.5""
                       IsHitTestVisible=""False""
                       Margin=""10,0,26,0""
                       VerticalAlignment=""Center""
                       HorizontalAlignment=""Left""
                       TextTrimming=""CharacterEllipsis""/>
            <Popup x:Name=""Popup""
                   Placement=""Bottom""
                   IsOpen=""{TemplateBinding IsDropDownOpen}""
                   StaysOpen=""False""
                   AllowsTransparency=""True""
                   Focusable=""False""
                   PopupAnimation=""Slide"">
              <Border Margin=""0,3,0,0""
                      MinWidth=""{TemplateBinding ActualWidth}""
                      MaxHeight=""260""
                      CornerRadius=""4""
                      Background=""#1E1F22""
                      BorderBrush=""#3F4147""
                      BorderThickness=""1""
                      Padding=""0,3"">
                <ScrollViewer VerticalScrollBarVisibility=""Auto"">
                  <ItemsPresenter KeyboardNavigation.DirectionalNavigation=""Contained""/>
                </ScrollViewer>
              </Border>
            </Popup>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Minimal Dark ProgressBar -->
  <Style TargetType=""ProgressBar"">
    <Setter Property=""Height"" Value=""6""/>
    <Setter Property=""Background"" Value=""#1E1F22""/>
    <Setter Property=""Foreground"" Value=""#00A8E8""/>
    <Setter Property=""BorderThickness"" Value=""0""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""ProgressBar"">
          <Border Background=""{TemplateBinding Background}"" CornerRadius=""3"">
            <Grid x:Name=""PART_Track"">
              <Border x:Name=""PART_Indicator"" HorizontalAlignment=""Left"" Background=""{TemplateBinding Foreground}"" CornerRadius=""3""/>
            </Grid>
          </Border>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

</ResourceDictionary>";

            return (ResourceDictionary)XamlReader.Parse(xaml);
        }
    }
}
