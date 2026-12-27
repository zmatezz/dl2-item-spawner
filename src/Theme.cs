using System;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;

namespace DL2ItemSpawner
{
    internal static class Theme
    {
        public static readonly Brush BgWindow = Freeze("#111318");
        public static readonly Brush BgPanel = Freeze("#181B22");
        public static readonly Brush BgCard = Freeze("#1F232C");
        public static readonly Brush BgInput = Freeze("#14171D");
        public static readonly Brush BorderBrush = Freeze("#2B303C");
        public static readonly Brush Accent = Freeze("#F5A623");
        public static readonly Brush AccentHover = Freeze("#FFB840");
        public static readonly Brush AccentSoft = Freeze("#2E2414");
        public static readonly Brush TextPrimary = Freeze("#ECEFF4");
        public static readonly Brush TextSecondary = Freeze("#8B95A7");
        public static readonly Brush TextMuted = Freeze("#5D6677");
        public static readonly Brush StatusGreen = Freeze("#2ECC71");
        public static readonly Brush StatusGreenBg = Freeze("#162B20");
        public static readonly Brush StatusRed = Freeze("#E74C3C");
        public static readonly Brush StatusRedBg = Freeze("#2D1819");
        public static readonly Brush StatusAmber = Freeze("#F5A623");
        public static readonly Brush StatusAmberBg = Freeze("#2B2314");

        // Rarity colors (matching Dying Light 2 aesthetic)
        public static readonly Brush RarityExotic = Freeze("#FF4D5A");
        public static readonly Brush RarityExoticBg = Freeze("#3A151B");
        public static readonly Brush RarityLegendary = Freeze("#FFD166");
        public static readonly Brush RarityLegendaryBg = Freeze("#382C13");
        public static readonly Brush RarityArtifact = Freeze("#FF9F1C");
        public static readonly Brush RarityArtifactBg = Freeze("#35220F");
        public static readonly Brush RarityUnique = Freeze("#B388FF");
        public static readonly Brush RarityUniqueBg = Freeze("#26193B");
        public static readonly Brush RarityRare = Freeze("#4EA8DE");
        public static readonly Brush RarityRareBg = Freeze("#142738");
        public static readonly Brush RarityUncommon = Freeze("#52B788");
        public static readonly Brush RarityUncommonBg = Freeze("#142B22");
        public static readonly Brush RarityCommon = Freeze("#A0A8B8");
        public static readonly Brush RarityCommonBg = Freeze("#22262E");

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
                default: return BgCard;
            }
        }

        public static Brush GetCategoryBrush(string category)
        {
            switch (category)
            {
                case "Weapons": return Freeze("#F5A623");
                case "Firearms": return Freeze("#FF6B6B");
                case "Craftplans": return Freeze("#4EA8DE");
                case "Throwables": return Freeze("#FF9F1C");
                case "Ammo & Bullets": return Freeze("#E0C068");
                case "Potions & Boosters": return Freeze("#52B788");
                case "Mods & Charms": return Freeze("#B388FF");
                case "Outfits & Gear": return Freeze("#64DFDF");
                case "Collectables": return Freeze("#A8DADC");
                case "Valuables": return Freeze("#FFD166");
                case "Quest & Events": return Freeze("#F28482");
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

  <SolidColorBrush x:Key=""BgWindow"" Color=""#111318""/>
  <SolidColorBrush x:Key=""BgPanel"" Color=""#181B22""/>
  <SolidColorBrush x:Key=""BgCard"" Color=""#1F232C""/>
  <SolidColorBrush x:Key=""BgHover"" Color=""#262B36""/>
  <SolidColorBrush x:Key=""BgInput"" Color=""#14171D""/>
  <SolidColorBrush x:Key=""BorderBrush"" Color=""#2B303C""/>
  <SolidColorBrush x:Key=""Accent"" Color=""#F5A623""/>
  <SolidColorBrush x:Key=""AccentHover"" Color=""#FFB840""/>
  <SolidColorBrush x:Key=""AccentPressed"" Color=""#D98F17""/>
  <SolidColorBrush x:Key=""TextPrimary"" Color=""#ECEFF4""/>
  <SolidColorBrush x:Key=""TextSecondary"" Color=""#8B95A7""/>

  <!-- ScrollBar Thumb -->
  <Style x:Key=""DarkScrollThumb"" TargetType=""Thumb"">
    <Setter Property=""SnapsToDevicePixels"" Value=""True""/>
    <Setter Property=""OverridesDefaultStyle"" Value=""True""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""Thumb"">
          <Border CornerRadius=""4"" Background=""#363D4C"" Margin=""1""/>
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

  <!-- Primary Accent Button -->
  <Style x:Key=""PrimaryButton"" TargetType=""Button"">
    <Setter Property=""Background"" Value=""{StaticResource Accent}""/>
    <Setter Property=""Foreground"" Value=""#111318""/>
    <Setter Property=""FontWeight"" Value=""Bold""/>
    <Setter Property=""FontSize"" Value=""13.5""/>
    <Setter Property=""BorderThickness"" Value=""0""/>
    <Setter Property=""Cursor"" Value=""Hand""/>
    <Setter Property=""Padding"" Value=""16,10""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""Button"">
          <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" CornerRadius=""6"" Padding=""{TemplateBinding Padding}"">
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
              <Setter TargetName=""bd"" Property=""Background"" Value=""#3A3327""/>
              <Setter Property=""Foreground"" Value=""#7D725D""/>
              <Setter Property=""Cursor"" Value=""Arrow""/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Secondary Button -->
  <Style x:Key=""SecondaryButton"" TargetType=""Button"">
    <Setter Property=""Background"" Value=""{StaticResource BgCard}""/>
    <Setter Property=""Foreground"" Value=""{StaticResource TextPrimary}""/>
    <Setter Property=""FontWeight"" Value=""SemiBold""/>
    <Setter Property=""FontSize"" Value=""12""/>
    <Setter Property=""BorderBrush"" Value=""{StaticResource BorderBrush}""/>
    <Setter Property=""BorderThickness"" Value=""1""/>
    <Setter Property=""Cursor"" Value=""Hand""/>
    <Setter Property=""Padding"" Value=""11,6""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""Button"">
          <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""{TemplateBinding BorderThickness}"" CornerRadius=""5"" Padding=""{TemplateBinding Padding}"">
            <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsMouseOver"" Value=""True"">
              <Setter TargetName=""bd"" Property=""Background"" Value=""{StaticResource BgHover}""/>
              <Setter TargetName=""bd"" Property=""BorderBrush"" Value=""#3D4556""/>
            </Trigger>
            <Trigger Property=""IsPressed"" Value=""True"">
              <Setter TargetName=""bd"" Property=""Background"" Value=""#2E3442""/>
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

  <!-- Dark TextBox -->
  <Style TargetType=""TextBox"">
    <Setter Property=""Background"" Value=""{StaticResource BgInput}""/>
    <Setter Property=""Foreground"" Value=""{StaticResource TextPrimary}""/>
    <Setter Property=""CaretBrush"" Value=""{StaticResource Accent}""/>
    <Setter Property=""SelectionBrush"" Value=""#66F5A623""/>
    <Setter Property=""BorderBrush"" Value=""{StaticResource BorderBrush}""/>
    <Setter Property=""BorderThickness"" Value=""1""/>
    <Setter Property=""Padding"" Value=""10,7""/>
    <Setter Property=""FontSize"" Value=""12.5""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""TextBox"">
          <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""{TemplateBinding BorderThickness}"" CornerRadius=""6"">
            <ScrollViewer x:Name=""PART_ContentHost"" Margin=""{TemplateBinding Padding}"" VerticalAlignment=""Center""/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsKeyboardFocused"" Value=""True"">
              <Setter TargetName=""bd"" Property=""BorderBrush"" Value=""{StaticResource Accent}""/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Dark ListBoxItem -->
  <Style x:Key=""DarkListItem"" TargetType=""ListBoxItem"">
    <Setter Property=""Foreground"" Value=""{StaticResource TextPrimary}""/>
    <Setter Property=""Background"" Value=""Transparent""/>
    <Setter Property=""Padding"" Value=""8,5""/>
    <Setter Property=""Margin"" Value=""2,1""/>
    <Setter Property=""BorderThickness"" Value=""0""/>
    <Setter Property=""HorizontalContentAlignment"" Value=""Stretch""/>
    <Setter Property=""Template"">
      <Setter.Value>
        <ControlTemplate TargetType=""ListBoxItem"">
          <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" CornerRadius=""5"" Padding=""{TemplateBinding Padding}"">
            <ContentPresenter/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsMouseOver"" Value=""True"">
              <Setter TargetName=""bd"" Property=""Background"" Value=""#222732""/>
            </Trigger>
            <Trigger Property=""IsSelected"" Value=""True"">
              <Setter TargetName=""bd"" Property=""Background"" Value=""#2F2617""/>
              <Setter Property=""Foreground"" Value=""#FFD166""/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

</ResourceDictionary>";

            return (ResourceDictionary)XamlReader.Parse(xaml);
        }
    }
}
