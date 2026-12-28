using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using WpfBorder = System.Windows.Controls.Border;

namespace OledCare.UI;

internal static class Theme
{
    public static readonly SolidColorBrush Bg = Freeze(Color.FromRgb(0, 0, 0));
    public static readonly SolidColorBrush Sidebar = Freeze(Color.FromRgb(5, 6, 9));
    public static readonly SolidColorBrush Card = Freeze(Color.FromRgb(10, 12, 17));
    public static readonly SolidColorBrush CardAlt = Freeze(Color.FromRgb(6, 8, 12));
    public static readonly SolidColorBrush Surface2 = Freeze(Color.FromRgb(16, 20, 28));
    public static readonly SolidColorBrush SurfaceHover = Freeze(Color.FromRgb(23, 29, 40));
    public static readonly SolidColorBrush SurfacePress = Freeze(Color.FromRgb(12, 15, 22));
    public static readonly SolidColorBrush Border = Freeze(Color.FromRgb(26, 31, 42));
    public static readonly SolidColorBrush BorderHi = Freeze(Color.FromRgb(42, 52, 68));
    public static readonly SolidColorBrush Accent = Freeze(Color.FromRgb(45, 212, 191));
    public static readonly SolidColorBrush AccentBg = Freeze(Color.FromArgb(26, 45, 212, 191));
    public static readonly SolidColorBrush AccentBgHover = Freeze(Color.FromArgb(44, 45, 212, 191));
    public static readonly SolidColorBrush AccentBorder = Freeze(Color.FromArgb(95, 45, 212, 191));
    public static readonly SolidColorBrush Text = Freeze(Color.FromRgb(218, 224, 234));
    public static readonly SolidColorBrush Title = Freeze(Color.FromRgb(240, 244, 250));
    public static readonly SolidColorBrush Muted = Freeze(Color.FromRgb(126, 136, 156));
    public static readonly SolidColorBrush Subtle = Freeze(Color.FromRgb(78, 88, 108));
    public static readonly SolidColorBrush Danger = Freeze(Color.FromRgb(248, 113, 113));
    public static readonly SolidColorBrush DangerBg = Freeze(Color.FromArgb(22, 248, 113, 113));
    public static readonly SolidColorBrush DangerBgHover = Freeze(Color.FromArgb(44, 248, 113, 113));
    public static readonly SolidColorBrush DangerBorder = Freeze(Color.FromArgb(88, 248, 113, 113));
    public static readonly SolidColorBrush Warn = Freeze(Color.FromRgb(251, 191, 36));
    public static readonly SolidColorBrush WarnBg = Freeze(Color.FromArgb(22, 251, 191, 36));
    public static readonly SolidColorBrush WarnBorder = Freeze(Color.FromArgb(85, 251, 191, 36));
    public static readonly SolidColorBrush TipBg = Freeze(Color.FromRgb(13, 17, 24));
    public static readonly SolidColorBrush TipBorder = Freeze(Color.FromRgb(42, 54, 74));

    public static SolidColorBrush Freeze(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    public static ImageSource? LoadEmbeddedIcon()
    {
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("OledCare.app.ico");
            if (stream is null) return null;
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            ms.Position = 0;
            var decoder = new IconBitmapDecoder(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var best = decoder.Frames.OrderByDescending(f => f.PixelWidth).FirstOrDefault();
            best?.Freeze();
            return best;
        }
        catch { return null; }
    }

    public static void ApplyTo(Window window)
    {
        var rd = window.Resources;
        rd[typeof(ToolTip)] = BuildToolTipStyle();
        rd[typeof(Slider)] = BuildSliderStyle();
        rd[typeof(ComboBox)] = BuildComboBoxStyle();
        rd[typeof(ComboBoxItem)] = BuildComboBoxItemStyle();
        rd[typeof(ScrollBar)] = BuildScrollBarStyle();
        rd[typeof(TextBox)] = BuildTextBoxStyle();
        ToolTipService.SetInitialShowDelay(window, 220);
        ToolTipService.SetShowDuration(window, 18000);
        ToolTipService.SetBetweenShowDelay(window, 120);
    }

    public static ToolTip MakeToolTip(string text) => new()
    {
        Content = new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 330,
            Foreground = Text,
            FontSize = 12,
            LineHeight = 17.5,
        },
        Style = BuildToolTipStyle(),
    };

    public static void SetTip(FrameworkElement el, string text)
    {
        ToolTipService.SetToolTip(el, MakeToolTip(text));
        ToolTipService.SetInitialShowDelay(el, 220);
        ToolTipService.SetShowDuration(el, 18000);
    }

    public static Style BuildToolTipStyle()
    {
        var style = new Style(typeof(ToolTip));
        style.Setters.Add(new Setter(Control.BackgroundProperty, TipBg));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, TipBorder));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(Control.ForegroundProperty, Text));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(11, 8, 11, 8)));
        style.Setters.Add(new Setter(FrameworkElement.MaxWidthProperty, 360.0));
        style.Setters.Add(new Setter(ToolTip.HasDropShadowProperty, true));

        var tpl = new ControlTemplate(typeof(ToolTip));
        var bd = new FrameworkElementFactory(typeof(WpfBorder));
        bd.SetValue(WpfBorder.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        bd.SetValue(WpfBorder.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        bd.SetValue(WpfBorder.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        bd.SetValue(WpfBorder.CornerRadiusProperty, new CornerRadius(8));
        bd.SetValue(WpfBorder.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        bd.SetValue(WpfBorder.SnapsToDevicePixelsProperty, true);
        bd.SetValue(UIElement.EffectProperty, new DropShadowEffect
        {
            BlurRadius = 14, ShadowDepth = 3, Opacity = 0.65, Color = Colors.Black,
        });
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        bd.AppendChild(cp);
        tpl.VisualTree = bd;
        style.Setters.Add(new Setter(Control.TemplateProperty, tpl));
        return style;
    }

    public static Style BuildButtonStyle(Brush hoverBg, Brush hoverBorder, Brush pressBg)
    {
        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(Control.FocusVisualStyleProperty, null));

        var tpl = new ControlTemplate(typeof(Button));
        var bd = new FrameworkElementFactory(typeof(WpfBorder), "bd");
        bd.SetValue(WpfBorder.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        bd.SetValue(WpfBorder.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        bd.SetValue(WpfBorder.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        bd.SetValue(WpfBorder.CornerRadiusProperty, new CornerRadius(8));
        bd.SetValue(WpfBorder.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        bd.SetValue(WpfBorder.SnapsToDevicePixelsProperty, true);

        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        cp.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
        bd.AppendChild(cp);
        tpl.VisualTree = bd;

        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(WpfBorder.BackgroundProperty, hoverBg, "bd"));
        hover.Setters.Add(new Setter(WpfBorder.BorderBrushProperty, hoverBorder, "bd"));
        tpl.Triggers.Add(hover);

        var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
        pressed.Setters.Add(new Setter(WpfBorder.BackgroundProperty, pressBg, "bd"));
        tpl.Triggers.Add(pressed);

        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45, "bd"));
        tpl.Triggers.Add(disabled);

        style.Setters.Add(new Setter(Control.TemplateProperty, tpl));
        return style;
    }

    public static Style BuildTextBoxStyle()
    {
        var style = new Style(typeof(TextBox));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Bg));
        style.Setters.Add(new Setter(Control.ForegroundProperty, Text));
        style.Setters.Add(new Setter(TextBoxBase.CaretBrushProperty, Accent));
        style.Setters.Add(new Setter(TextBoxBase.SelectionBrushProperty, AccentBgHover));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, Border));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(9, 4, 9, 4)));
        style.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
        style.Setters.Add(new Setter(Control.FocusVisualStyleProperty, null));

        var tpl = new ControlTemplate(typeof(TextBox));
        var bd = new FrameworkElementFactory(typeof(WpfBorder), "bd");
        bd.SetValue(WpfBorder.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        bd.SetValue(WpfBorder.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        bd.SetValue(WpfBorder.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        bd.SetValue(WpfBorder.CornerRadiusProperty, new CornerRadius(7));
        bd.SetValue(WpfBorder.SnapsToDevicePixelsProperty, true);

        var host = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost");
        host.SetValue(FrameworkElement.MarginProperty, new Thickness(0));
        host.SetValue(Control.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        host.SetValue(FrameworkElement.VerticalAlignmentProperty, new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
        bd.AppendChild(host);
        tpl.VisualTree = bd;

        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(WpfBorder.BorderBrushProperty, BorderHi, "bd"));
        tpl.Triggers.Add(hover);

        var focus = new Trigger { Property = UIElement.IsKeyboardFocusWithinProperty, Value = true };
        focus.Setters.Add(new Setter(WpfBorder.BorderBrushProperty, AccentBorder, "bd"));
        tpl.Triggers.Add(focus);

        style.Setters.Add(new Setter(Control.TemplateProperty, tpl));
        return style;
    }

    public static Style BuildSliderStyle() => (Style)System.Windows.Markup.XamlReader.Parse(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
       TargetType='Slider'>
  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='Cursor' Value='Hand'/>
  <Setter Property='Height' Value='24'/>
  <Setter Property='VerticalAlignment' Value='Center'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='Slider'>
        <Grid VerticalAlignment='Center' Background='Transparent'>
          <Border Height='4' CornerRadius='2' Background='#1C2433' VerticalAlignment='Center'/>
          <Track x:Name='PART_Track' VerticalAlignment='Center'>
            <Track.DecreaseRepeatButton>
              <RepeatButton Command='Slider.DecreaseLarge' Focusable='False'>
                <RepeatButton.Template>
                  <ControlTemplate TargetType='RepeatButton'>
                    <Border Height='4' CornerRadius='2,0,0,2' Margin='0,0,-7,0' Background='#2DD4BF' VerticalAlignment='Center'/>
                  </ControlTemplate>
                </RepeatButton.Template>
              </RepeatButton>
            </Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton>
              <RepeatButton Command='Slider.IncreaseLarge' Focusable='False'>
                <RepeatButton.Template>
                  <ControlTemplate TargetType='RepeatButton'>
                    <Border Height='14' Background='Transparent'/>
                  </ControlTemplate>
                </RepeatButton.Template>
              </RepeatButton>
            </Track.IncreaseRepeatButton>
            <Track.Thumb>
              <Thumb x:Name='thumb' Width='14' Height='14' Cursor='Hand' Panel.ZIndex='2'>
                <Thumb.Template>
                  <ControlTemplate TargetType='Thumb'>
                    <Grid>
                      <Ellipse x:Name='halo' Fill='#262DD4BF' Margin='-4' Opacity='0'/>
                      <Ellipse Fill='#2DD4BF' Stroke='#04070A' StrokeThickness='1.5'/>
                    </Grid>
                    <ControlTemplate.Triggers>
                      <Trigger Property='IsMouseOver' Value='True'>
                        <Setter TargetName='halo' Property='Opacity' Value='1'/>
                      </Trigger>
                      <Trigger Property='IsDragging' Value='True'>
                        <Setter TargetName='halo' Property='Opacity' Value='1'/>
                      </Trigger>
                    </ControlTemplate.Triggers>
                  </ControlTemplate>
                </Thumb.Template>
              </Thumb>
            </Track.Thumb>
          </Track>
        </Grid>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");

    public static Style BuildComboBoxStyle() => (Style)System.Windows.Markup.XamlReader.Parse(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
       TargetType='ComboBox'>
  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='Foreground' Value='#DAE0EA'/>
  <Setter Property='Background' Value='#06080C'/>
  <Setter Property='BorderBrush' Value='#1E2635'/>
  <Setter Property='BorderThickness' Value='1'/>
  <Setter Property='Padding' Value='11,7,28,7'/>
  <Setter Property='Cursor' Value='Hand'/>
  <Setter Property='FontSize' Value='12.5'/>
  <Setter Property='SnapsToDevicePixels' Value='True'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='ComboBox'>
        <Grid>
          <ToggleButton x:Name='toggle' Focusable='False' ClickMode='Press'
                        IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
            <ToggleButton.Template>
              <ControlTemplate TargetType='ToggleButton'>
                <Border x:Name='bd' Background='#06080C' BorderBrush='#1E2635' BorderThickness='1' CornerRadius='8'>
                  <Grid>
                    <Grid.ColumnDefinitions>
                      <ColumnDefinition/>
                      <ColumnDefinition Width='28'/>
                    </Grid.ColumnDefinitions>
                    <Path Grid.Column='1' Data='M 0 0 L 4.5 4.5 L 9 0' Stroke='#8C96AA' StrokeThickness='1.5'
                          StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round'
                          HorizontalAlignment='Center' VerticalAlignment='Center'/>
                  </Grid>
                </Border>
                <ControlTemplate.Triggers>
                  <Trigger Property='IsMouseOver' Value='True'>
                    <Setter TargetName='bd' Property='Background' Value='#0D1119'/>
                    <Setter TargetName='bd' Property='BorderBrush' Value='#324056'/>
                  </Trigger>
                  <Trigger Property='IsChecked' Value='True'>
                    <Setter TargetName='bd' Property='BorderBrush' Value='#5F2DD4BF'/>
                  </Trigger>
                </ControlTemplate.Triggers>
              </ControlTemplate>
            </ToggleButton.Template>
          </ToggleButton>
          <ContentPresenter IsHitTestVisible='False'
                            Content='{TemplateBinding SelectionBoxItem}'
                            ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}'
                            Margin='{TemplateBinding Padding}'
                            VerticalAlignment='Center' HorizontalAlignment='Left'/>
          <Popup x:Name='PART_Popup' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}'
                 AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>
            <Border Margin='0,4,0,0' MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}'
                    MaxHeight='260' Background='#0B0E14' BorderBrush='#273245' BorderThickness='1'
                    CornerRadius='8' Padding='4'>
              <Border.Effect>
                <DropShadowEffect BlurRadius='16' ShadowDepth='4' Opacity='0.75' Color='Black'/>
              </Border.Effect>
              <ScrollViewer SnapsToDevicePixels='True'>
                <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Contained'/>
              </ScrollViewer>
            </Border>
          </Popup>
        </Grid>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");

    public static Style BuildComboBoxItemStyle() => (Style)System.Windows.Markup.XamlReader.Parse(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
       TargetType='ComboBoxItem'>
  <Setter Property='Foreground' Value='#D6DCE6'/>
  <Setter Property='Padding' Value='10,7'/>
  <Setter Property='Cursor' Value='Hand'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='ComboBoxItem'>
        <Border x:Name='bd' Background='Transparent' CornerRadius='6' Padding='{TemplateBinding Padding}' Margin='0,1'>
          <ContentPresenter/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsHighlighted' Value='True'>
            <Setter TargetName='bd' Property='Background' Value='#141B26'/>
            <Setter Property='Foreground' Value='#F1F5F9'/>
          </Trigger>
          <Trigger Property='IsSelected' Value='True'>
            <Setter TargetName='bd' Property='Background' Value='#1A2DD4BF'/>
            <Setter Property='Foreground' Value='#2DD4BF'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");

    public static Style BuildScrollBarStyle() => (Style)System.Windows.Markup.XamlReader.Parse(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
       TargetType='ScrollBar'>
  <Setter Property='Background' Value='Transparent'/>
  <Setter Property='Width' Value='7'/>
  <Setter Property='MinWidth' Value='7'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='ScrollBar'>
        <Track x:Name='PART_Track' IsDirectionReversed='True'>
          <Track.Thumb>
            <Thumb>
              <Thumb.Template>
                <ControlTemplate TargetType='Thumb'>
                  <Border x:Name='b' Background='#1F2736' CornerRadius='3.5' Margin='1,2'/>
                  <ControlTemplate.Triggers>
                    <Trigger Property='IsMouseOver' Value='True'>
                      <Setter TargetName='b' Property='Background' Value='#38455E'/>
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </Thumb.Template>
            </Thumb>
          </Track.Thumb>
        </Track>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
  <Style.Triggers>
    <Trigger Property='Orientation' Value='Horizontal'>
      <Setter Property='Height' Value='7'/>
      <Setter Property='MinHeight' Value='7'/>
      <Setter Property='Width' Value='Auto'/>
    </Trigger>
  </Style.Triggers>
</Style>");
}
