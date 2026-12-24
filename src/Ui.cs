using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Windows.Automation;
using System.Windows.Markup;

namespace Nox
{
    internal sealed partial class Dock
    {
        public static SolidColorBrush ColorOf(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze(); return b;
        }
        public static readonly Brush Bg=ColorOf("#11141C"), Ink=ColorOf("#F3F6FF"), Faint=ColorOf("#99A5BD"),
            Shade=ColorOf("#1B202B"), Edge=ColorOf("#2B3342"), Mint=ColorOf("#66E5D6"), Lilac=ColorOf("#B6A0FF"),
            Dark=ColorOf("#0B2226"), MintWell=ColorOf("#193438"), Pink=ColorOf("#FF99B0"),
            Clear=Brushes.Transparent, Muted=ColorOf("#B6C1D5");
        public static readonly Brush[] Tints={Mint,Lilac,ColorOf("#FFBA8C"),ColorOf("#83BBFF"),Pink};
        public static readonly Brush[] Wells={MintWell,ColorOf("#302A48"),ColorOf("#3F2B27"),ColorOf("#1F324A"),ColorOf("#3C2633")};
        static readonly Dictionary<string,string> Symbols = new Dictionary<string,string> {
            {"Chat","M5 4 H19 Q21 4 21 7 V15 Q21 18 18 18 H11 L5 22 V18 Q2 18 2 15 V7 Q2 4 5 4 Z M7 9 H16 M7 13 H13"},
            {"Agents","M3 21 V19 C3 13 15 13 15 19 V21 M9 4 A4 4 0 1 1 8.99 4 M16 5 C20 5 21 11 16 12 M17 15 C21 15 22 18 22 21"},
            {"Arcade","M8 6 H16 Q20 6 21 10 L23 17 Q23 22 19 19 L16 16 H8 L5 19 Q1 22 1 17 L3 10 Q4 6 8 6 Z M6 11 H10 M8 9 V13 M16 12 h0.35 M18 10 h0.35"},
            {"gear","M10 2 H14 L14.8 4.7 L17 5.8 L19.5 5 L21.7 8.5 L19.5 10.5 V13.5 L21.7 15.5 L19.5 19 L17 18.2 L14.8 19.3 L14 22 H10 L9.2 19.3 L7 18.2 L4.5 19 L2.3 15.5 L4.5 13.5 V10.5 L2.3 8.5 L4.5 5 L7 5.8 L9.2 4.7 Z M12 8.5 A3.5 3.5 0 1 0 12.01 8.5"},
            {"up","M5 15 L12 8 19 15"}, {"down","M5 9 L12 16 19 9"}, {"right","M9 5 L16 12 9 19"},
            {"send","M12 20 V4 M5 11 L12 4 19 11"}, {"back","M20 12 H4 M11 5 L4 12 11 19"},
            {"plus","M4 12 H20 M12 4 V20"}, {"edit","M4 20 L5 15 L16 4 Q18 2 20 4 Q22 6 20 8 L9 19 Z M14 6 L18 10"},
            {"copy","M5 16 H3 V3 H16 V5 M8 8 H21 V21 H8 Z"},
            {"launch","M6 18 L19 5 M6 5 H19 V18"}, {"tick","M4 12 L10 18 21 6"},
            {"pulse","M1 12 H6 L9 4 14 20 17 12 H23"},
            {"calendar","M4 5 H20 V21 H4 Z M8 3 V7 M16 3 V7 M4 10 H20 M8 15 H12"},
            {"spark","M11 2 Q11 11 2 12 Q11 13 11 22 Q12 13 21 12 Q12 11 11 2 Z M20 2 V6 M18 4 H22"},
            {"terminal","M4 6 L10 12 4 18 M13 18 H21"},
            {"stop","M6 6 H18 V18 H6 Z"}, {"close","M5 5 L19 19 M19 5 L5 19"},
            {"lock","M5 10 H19 V21 H5 Z M8 10 V7 A4 4 0 0 1 16 7 V10 M12 14 V17"},
            {"power","M12 2 V11 M6 6 A9 9 0 1 0 18 6"},
            {"claude","M12 2 V22 M2 12 H22 M5 5 L19 19 M19 5 L5 19 M8 3 L16 21 M3 8 L21 16 M3 16 L21 8 M8 21 L16 3"},
            {"bin","M3 6 H21 M6 6 L7 21 H17 L18 6 M9 5 V3 H15 V5 M10 10 V17 M14 10 V17"}
            ,{"search","M15 15 L21 21 M16 10 A6 6 0 1 1 4 10 A6 6 0 1 1 16 10"}
            ,{"folder","M3 6 H9 L11 8 H21 V20 H3 Z M3 10 H21"}
            ,{"quote","M4 7 H10 V13 H6 L4 17 M14 7 H20 V13 H16 L14 17"}
            ,{"clock","M12 3 A9 9 0 1 1 11.99 3 M12 7 V12 L16 14"}
            ,{"pin","M7 3 H17 L15.5 10 L19 14 H5 L8.5 10 Z M12 14 V22"}
            ,{"mic","M9 6 A3 3 0 0 1 15 6 V12 A3 3 0 0 1 9 12 Z M5 11 V12 A7 7 0 0 0 19 12 V11 M12 19 V22"}
        };
        public static FrameworkElement Symbol(string name, Brush color, double size=18)
        {
            var c = new Canvas { Width=24, Height=24, IsHitTestVisible=false };
            c.Children.Add(new Path {Data=Geometry.Parse(Symbols[name]),Stroke=color,StrokeThickness=name=="send"?2.5:1.85,
                StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
                Fill=name=="stop"?color:null});
            return new Viewbox { Width=size,Height=size,Child=c,VerticalAlignment=VerticalAlignment.Center };
        }
        public static TextBlock Label(string text, double size=14, Brush color=null, bool bold=false)
        {
            return new TextBlock { Text=text, FontSize=size, Foreground=color??Ink, FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
                VerticalAlignment=VerticalAlignment.Center, TextTrimming=TextTrimming.CharacterEllipsis };
        }
        public static TextBlock Wrap(string text, double size=13, Brush color=null)
        {
            var t=Label(text,size,color??Faint); t.TextWrapping=TextWrapping.Wrap; t.TextTrimming=TextTrimming.None; t.LineHeight=Math.Round(size*1.48); return t;
        }
        public static T Gap<T>(T element,double l,double t=0,double r=0,double b=0) where T:FrameworkElement
        {
            element.Margin=new Thickness(l,t,r,b); return element;
        }
        public static T Align<T>(T el,HorizontalAlignment h=HorizontalAlignment.Center) where T:FrameworkElement
        {
            el.HorizontalAlignment=h; return el;
        }
        public static StackPanel Row(params UIElement[] children)
        {
            var s=new StackPanel {Orientation=Orientation.Horizontal, VerticalAlignment=VerticalAlignment.Center};
            foreach(var c in children) if(c!=null) s.Children.Add(c);return s;
        }
        public static StackPanel Stack(params UIElement[] children)
        {
            var s=new StackPanel();
            foreach(var c in children) if(c!=null) s.Children.Add(c);return s;
        }
        public static Grid Layout(bool vertical,params double[] parts)
        {
            var g=new Grid();
            foreach(double p in parts)
            {
                var len=p<0?new GridLength(-p,GridUnitType.Star):p==0?GridLength.Auto:new GridLength(p);
                if(vertical) g.RowDefinitions.Add(new RowDefinition{Height=len});
                else g.ColumnDefinitions.Add(new ColumnDefinition{Width=len});
            }
            return g;
        }
        public static T Add<T>(Grid g,T element,int row=0,int col=0) where T:UIElement
        {
            Grid.SetRow(element,row); Grid.SetColumn(element,col); g.Children.Add(element); return element;
        }
        public static Grid Pair(FrameworkElement left, FrameworkElement right)
        {
            var g=Layout(false,-1,0); Add(g,left); Add(g,right,0,1); return g;
        }
        public static Border Box(FrameworkElement child,Brush color,double radius=12, double pad=0, Brush line=null)
        {
            return new Border {Child=child,CornerRadius=new CornerRadius(radius),Background=color,Padding=new Thickness(pad),
                BorderBrush=line,BorderThickness=new Thickness(line==null?0:1)};
        }
        public static Border Dot(Brush brush,double size=7)
        {
            return new Border {Height=size,Width=size,Background=brush,CornerRadius=new CornerRadius(size/2)};
        }
        static readonly ControlTemplate ButtonTemplate = (ControlTemplate)XamlReader.Parse(@"
          <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
           <Grid>
            <Border x:Name='block' CornerRadius='11' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' Padding='{TemplateBinding Padding}'>
             <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/>
            </Border>
            <Border x:Name='wash' CornerRadius='11' IsHitTestVisible='False'/>
           </Grid>
           <ControlTemplate.Triggers>
             <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='wash' Property='Background' Value='#12DBF8FF'/></Trigger>
             <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='wash' Property='BorderBrush' Value='#80ECDF'/><Setter TargetName='wash' Property='BorderThickness' Value='1'/></Trigger>
             <Trigger Property='IsPressed' Value='True'><Setter TargetName='wash' Property='Background' Value='#28000000'/></Trigger>
             <Trigger Property='IsEnabled' Value='False'><Setter TargetName='block' Property='Opacity' Value='0.5'/></Trigger>
           </ControlTemplate.Triggers>
          </ControlTemplate>");
        static readonly ControlTemplate TextTemplate=(ControlTemplate)XamlReader.Parse(@"
          <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='TextBox'>
            <ScrollViewer Name='PART_ContentHost' Focusable='False' HorizontalScrollBarVisibility='Hidden' VerticalScrollBarVisibility='Hidden' />
          </ControlTemplate>");
        public static Button ButtonOf(FrameworkElement content,Action click,Brush fill=null,double h=36,double w=Double.NaN,string tip=null,Brush line=null)
        {
            var btn=new Button {Content=content,Template=ButtonTemplate,Background=fill??Clear,Height=h,Width=w,BorderBrush=line??Clear,
                BorderThickness=new Thickness(line==null?0:1),Cursor=Cursors.Hand,FocusVisualStyle=null,HorizontalContentAlignment=HorizontalAlignment.Center};
            if(tip!=null){ btn.ToolTip=tip;AutomationProperties.SetName(btn,tip); }
            if(click!=null)btn.Click+=delegate{click();};
            return btn;
        }
        public static Button Square(string icon, string tip, Action click, Brush color=null, Brush fill=null,double size=34)
        {
            return ButtonOf(Symbol(icon,color??Muted,19),click,fill,size,size,tip);
        }
        public static Button ActionBtn(string title, Action click, Brush bg=null, Brush fg=null,string icon=null,double height=36)
        {
            var content = Row(icon==null?null:Gap(Symbol(icon,fg??Ink,16),0,0,6),Label(title,13,fg??Ink,true));
            var btn = ButtonOf(content,click,bg??Shade,height);
            btn.Padding=new Thickness(12,0,12,0);
            AutomationProperties.SetName(btn,title);return btn;
        }
        public static TextBox Input(string value,int max,bool multi=false)
        {
            var b=new TextBox { Text=value??"",MaxLength=max,Template=TextTemplate,Foreground=Ink, Background=Clear, CaretBrush=Mint,
                SelectionBrush=ColorOf("#497F8E"),FontSize=14.5,TextWrapping=multi?TextWrapping.Wrap:TextWrapping.NoWrap,AcceptsReturn=multi,
                VerticalContentAlignment=multi?VerticalAlignment.Top:VerticalAlignment.Center, BorderThickness=new Thickness(0),Padding=new Thickness(0),
                VerticalScrollBarVisibility=ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden };
            return b;
        }
        static readonly Style ThinScroll=(Style)XamlReader.Parse(@"
          <Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
           <Setter Property='Width' Value='8'/><Setter Property='MinWidth' Value='8'/>
           <Setter Property='Template'><Setter.Value>
             <ControlTemplate TargetType='ScrollBar'>
              <Track x:Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical'>
               <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>
               <Track.Thumb><Thumb MinHeight='18' Background='#435168'>
                <Thumb.Template><ControlTemplate TargetType='Thumb'>
                 <Border Background='{TemplateBinding Background}' CornerRadius='3' Margin='3,0,0,0'/>
                 <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter Property='Background' Value='#8799B5'/></Trigger></ControlTemplate.Triggers>
                </ControlTemplate></Thumb.Template>
               </Thumb></Track.Thumb>
               <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>
              </Track>
             </ControlTemplate>
           </Setter.Value></Setter>
          </Style>");
        public static ScrollViewer Scroll(FrameworkElement el)
        {
            var s=new ScrollViewer {Content=el,VerticalScrollBarVisibility=ScrollBarVisibility.Auto, HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false,PanningMode=PanningMode.VerticalOnly};
            s.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)]=ThinScroll;
            return s;
        }
        public static FrameworkElement Avatar(Agent a,double size)
        {
            if(a.Color==0 && a.Name=="Nox") return NoxArt.Face(size);
            var icon=Label(a.Name.Substring(0,1).ToUpperInvariant(),size*0.47,Tints[a.Color],true);
            var outer=Box(Align(icon),Wells[a.Color],size*0.36);
            outer.Width=outer.Height=size; return outer;
        }
    }
}
