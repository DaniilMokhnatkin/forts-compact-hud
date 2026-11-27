using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace FortsSetup {
    // Where on the picture the player aims: click the enlarged image, see the result as the game will draw it.
    public sealed class CursorHotspotDialog : SheetView {
        public Point Hotspot {get;private set;}
        readonly CursorImage image;
        readonly CursorRole role;
        readonly int percent;
        readonly bool english;
        const double Side=300,Inset=14;
        Button done;
        readonly double scale,left,top;
        readonly Canvas marker=new Canvas{Width=Side,Height=Side,IsHitTestVisible=false};
        readonly Grid ring=new Grid{Width=22,Height=22};
        readonly Image result=new Image{Width=128,Height=128};
        readonly TextBlock note=new TextBlock{TextWrapping=TextWrapping.Wrap,FontSize=11.5,Margin=new Thickness(0,10,0,0)};
        public readonly Border Editor;
        public bool CanApply {get{return done==null||done.IsEnabled;}}
        string T(string ru,string en){return english?en:ru;}

        public CursorHotspotDialog(Window owner,CursorImage source,CursorRole cursorRole,bool en,int size,BitmapSource scene):base(owner) {
            image=source;role=cursorRole;english=en;percent=size;
            Hotspot=Clamp(source.Hotspot);
            Width=560;Height=468;
            var body=Layout(T("Точка клика","Click point"),T("Нажми на ту точку картинки, которой целишься. Стрелки двигают на один пиксель.","Click the point of the picture you aim with. Arrow keys move it by one pixel."),T("Закрыть","Close"));
            body.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});body.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            var columns=new Grid();columns.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});columns.ColumnDefinitions.Add(new ColumnDefinition());body.Children.Add(columns);

            var bitmap=source.Bitmap;
            scale=Math.Min((Side-2*Inset)/bitmap.PixelWidth,(Side-2*Inset)/bitmap.PixelHeight);
            left=(Side-bitmap.PixelWidth*scale)/2;top=(Side-bitmap.PixelHeight*scale)/2;
            var picture=new Image{Source=bitmap,Width=bitmap.PixelWidth*scale,Height=bitmap.PixelHeight*scale,Stretch=Stretch.Fill};
            RenderOptions.SetBitmapScalingMode(picture,bitmap.PixelWidth<=96?BitmapScalingMode.NearestNeighbor:BitmapScalingMode.HighQuality);
            var stage=new Canvas{Width=Side,Height=Side,Background=Checker()};
            Canvas.SetLeft(picture,left);Canvas.SetTop(picture,top);stage.Children.Add(picture);
            ring.Children.Add(new Ellipse{Stroke=Brushes.White,StrokeThickness=3.5});
            ring.Children.Add(new Ellipse{Stroke=Sheet.Colour("#FF3B30"),StrokeThickness=1.8,Margin=new Thickness(0.85)});
            ring.Children.Add(new Ellipse{Fill=Sheet.Colour("#FF3B30"),Width=4,Height=4});
            marker.Children.Add(ring);
            var layers=new Grid();layers.Children.Add(stage);layers.Children.Add(marker);
            // the picture sits inside a margin, so no corner of it (where tips usually are) gets rounded away
            Editor=new Border{Width=Side,Height=Side,Child=layers,Focusable=true,Cursor=Cursors.Cross,FocusVisualStyle=(Style)owner.FindResource("Focus")};
            AutomationProperties.SetName(Editor,T("Картинка курсора. Стрелки двигают точку клика.","Cursor picture. Arrow keys move the click point."));
            columns.Children.Add(Editor);

            var side=new StackPanel{Margin=new Thickness(18,0,0,0)};Grid.SetColumn(side,1);columns.Children.Add(side);
            side.Children.Add(Sheet.Caption(owner,T("Так увидит игра","As the game draws it"),new Thickness(0,0,0,8)));
            var preview=new Grid{Width=190,Height=170};
            preview.Children.Add(new Image{Source=scene,Stretch=Stretch.UniformToFill});
            RenderOptions.SetBitmapScalingMode(result,BitmapScalingMode.HighQuality);preview.Children.Add(result);
            side.Children.Add(new Squircle{Radius=14,ClipChild=true,Child=preview,HorizontalAlignment=HorizontalAlignment.Left});
            side.Children.Add(note);

            Editor.MouseLeftButtonDown+=(s,e)=>{Editor.CaptureMouse();Editor.Focus();Pick(e.GetPosition(Editor));e.Handled=true;};
            Editor.MouseMove+=(s,e)=>{if(Editor.IsMouseCaptured)Pick(e.GetPosition(Editor));};
            Editor.MouseLeftButtonUp+=(s,e)=>Editor.ReleaseMouseCapture();
            Editor.KeyDown+=(s,e)=>{
                var p=Hotspot;
                if(e.Key==Key.Left)p.X--;else if(e.Key==Key.Right)p.X++;else if(e.Key==Key.Up)p.Y--;else if(e.Key==Key.Down)p.Y++;else return;
                SetHotspot(p);e.Handled=true;
            };

            var footer=new DockPanel{Margin=new Thickness(0,16,0,0),LastChildFill=false};Grid.SetRow(footer,1);body.Children.Add(footer);
            var auto=new Button{Style=Sheet.Style(owner,"Secondary"),Content=T("Определить самому","Detect automatically")};
            AutomationProperties.SetAutomationId(auto,"HotspotAuto");DockPanel.SetDock(auto,Dock.Left);footer.Children.Add(auto);
            auto.Click+=(s,e)=>SetHotspot(CursorArt.AutoHotspot(image.Bitmap,role));
            var apply=new Button{Style=Sheet.Style(owner,"Primary"),Content=T("Готово","Done"),IsDefault=true};done=apply;
            AutomationProperties.SetAutomationId(apply,"HotspotDone");DockPanel.SetDock(apply,Dock.Right);footer.Children.Add(apply);apply.Click+=(s,e)=>DialogResult=true;
            var cancel=new Button{Style=Sheet.Style(owner,"Secondary"),Content=T("Отмена","Cancel"),IsCancel=true,Margin=new Thickness(0,0,10,0),MinWidth=104};
            DockPanel.SetDock(cancel,Dock.Right);footer.Children.Add(cancel);cancel.Click+=(s,e)=>Close();
            Draw();
        }
        Point Clamp(Point p){return new Point(Math.Max(0,Math.Min(image.Bitmap.PixelWidth-1,Math.Floor(p.X))),Math.Max(0,Math.Min(image.Bitmap.PixelHeight-1,Math.Floor(p.Y))));}
        void Pick(Point at){SetHotspot(new Point((at.X-left)/scale,(at.Y-top)/scale));}
        public void SetHotspot(Point pixel){Hotspot=Clamp(pixel);Draw();}
        void Draw() {
            Canvas.SetLeft(ring,left+(Hotspot.X+0.5)*scale-11);Canvas.SetTop(ring,top+(Hotspot.Y+0.5)*scale-11);
            var candidate=new CursorImage{Bitmap=image.Bitmap,Hotspot=Hotspot};
            try{
                var texture=CursorArt.Compose(candidate,role,percent);result.Source=texture;
                var box=WindowController.OpaqueBounds(texture);
                result.RenderTransform=new TranslateTransform(Math.Round(64-(box.X+box.Width/2.0)*2),Math.Round(64-(box.Y+box.Height/2.0)*2));
                double lost=CursorArt.ClippedFraction(candidate,role);
                // a click point far from the edge can also force the art to shrink
                bool shrunk=box.Height<(role==CursorRole.Pointer?59:role==CursorRole.Link?43:34)*percent/100.0*0.8;
                note.Text=lost>0.02?String.Format(T("Обрежется примерно {0}% картинки: игра не рисует ничего левее и выше точки клика.","About {0}% of the picture will be cut off: the game draws nothing left of or above the click point."),Math.Max(1,(int)Math.Round(lost*100))):
                    shrunk?T("Картинка уменьшится, чтобы поместиться с этой точкой клика.","The picture is made smaller to fit with this click point."):
                    T("Картинка помещается целиком.","The whole picture fits.");
                note.Foreground=Sheet.Colour(lost>0.02||shrunk?"#FFB340":"#5CD67A");
                if(done!=null)done.IsEnabled=true;
            }catch(Exception e){result.Source=null;note.Text=english?"The cursor would be invisible: choose another click point.":e.Message;note.Foreground=Sheet.Res(OwnerWindow,"Danger");if(done!=null)done.IsEnabled=false;}
        }
        static Brush Checker() {
            var drawing=new DrawingGroup();
            drawing.Children.Add(new GeometryDrawing(Sheet.Colour("#3A3A3F"),null,new RectangleGeometry(new Rect(0,0,20,20))));
            var squares=new GeometryGroup();squares.Children.Add(new RectangleGeometry(new Rect(0,0,10,10)));squares.Children.Add(new RectangleGeometry(new Rect(10,10,10,10)));
            drawing.Children.Add(new GeometryDrawing(Sheet.Colour("#47474E"),null,squares));
            var brush=new DrawingBrush(drawing){TileMode=TileMode.Tile,Viewport=new Rect(0,0,20,20),ViewportUnits=BrushMappingMode.Absolute};brush.Freeze();return brush;
        }
    }
}
