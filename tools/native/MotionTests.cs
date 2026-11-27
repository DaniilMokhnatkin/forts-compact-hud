using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Xml;
using FortsSetup;

static class MotionTests {
    static int checks;
    static readonly DependencyProperty X=TranslateTransform.XProperty,Fade=UIElement.OpacityProperty,Wide=FrameworkElement.WidthProperty;
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;Console.WriteLine("PASS "+name);}
    static void Reject<T>(Action action,string name) where T:Exception {try{action();}catch(T){Check(true,name);return;}throw new Exception(name);}
    static void Pump(int ms){var frame=new DispatcherFrame();var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};timer.Tick+=(s,e)=>{timer.Stop();frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);}
    static bool Wait(Func<bool> predicate){var watch=Stopwatch.StartNew();while(!predicate()){if(watch.ElapsedMilliseconds>6000)return false;Pump(5);}return true;}
    static bool Idle(){return Wait(()=>Motion.ActiveCount==0&&!Motion.Ticking);}
    static List<double> Record(TranslateTransform move){var values=new List<double>();move.Changed+=(s,e)=>values.Add(move.X);return values;}
    static string F(double value){return value.ToString("0.####",System.Globalization.CultureInfo.InvariantCulture);}

    // RK4 of x'' = -w^2 (x - target) - 2 z w x' with a 10 us step: an independent reference.
    static void Integrate(ref double x,ref double v,double target,SpringParams p,double duration) {
        double w=2*Math.PI/p.Response,k=w*w,c=2*p.Damping*w;
        int n=Math.Max(1,(int)Math.Ceiling(duration/1e-5));double h=duration/n;
        for(int i=0;i<n;i++) {
            double a1=-k*(x-target)-c*v;
            double x2=x+v*h/2,v2=v+a1*h/2,a2=-k*(x2-target)-c*v2;
            double x3=x+v2*h/2,v3=v+a2*h/2,a3=-k*(x3-target)-c*v3;
            double x4=x+v3*h,v4=v+a3*h,a4=-k*(x4-target)-c*v4;
            x+=h*(v+2*v2+2*v3+v4)/6;v+=h*(a1+2*a2+2*a3+a4)/6;
        }
    }
    static double Peak(SpringParams p,double from,double to,out double final) {
        var spring=new Spring(from,p);spring.Retarget(to);double peak=from,sign=Math.Sign(to-from);
        for(int i=0;i<24000&&spring.Step(1.0/960);i++)if((spring.Value-peak)*sign>0)peak=spring.Value;
        final=spring.Value;return peak;
    }

    static void Mathematics() {
        Check(SpringParams.Smooth.Response==0.50&&SpringParams.Smooth.Damping==1.00&&SpringParams.Snappy.Response==0.38&&SpringParams.Snappy.Damping==0.86
            &&SpringParams.Bouncy.Response==0.45&&SpringParams.Bouncy.Damping==0.70&&SpringParams.Interactive.Response==0.15&&SpringParams.Interactive.Damping==0.86,"presets match the specification");
        double worstX=0,worstV=0;int samples=0;
        foreach(double response in new[]{0.15,0.38,0.50})foreach(double damping in new[]{0.05,0.3,0.7,0.86,0.9998,1.0,1.0002,1.5,3.0}) {
            var p=new SpringParams(response,damping);var spring=new Spring(0,p){Epsilon=1e-12};spring.Retarget(100);
            double x=0,v=0,target=100,time=0;var steps=new[]{0.001,0.0166,0.007,0.033,0.0042};
            for(int i=0;time<0.6;i++) {
                if(time>0.11&&target==100) {target=-40;spring.Retarget(target);} // mid-flight, with velocity
                double dt=steps[i%steps.Length];time+=dt;spring.Step(dt);Integrate(ref x,ref v,target,p,dt);
                worstX=Math.Max(worstX,Math.Abs(spring.Value-x));worstV=Math.Max(worstV,Math.Abs(spring.Velocity-v));samples++;
            }
        }
        Check(worstX<1e-6&&worstV<1e-4,"analytic solution matches RK4 in all three regimes ("+samples+" samples, max error x "+worstX.ToString("0.0e0")+", v "+worstV.ToString("0.0e0")+")");
        var one=new Spring(0,SpringParams.Bouncy);var many=new Spring(0,SpringParams.Bouncy);one.Retarget(100);many.Retarget(100);
        one.Step(0.2);for(int i=0;i<200;i++)many.Step(0.001);
        Check(Math.Abs(one.Value-many.Value)<1e-9&&Math.Abs(one.Velocity-many.Velocity)<1e-7,"result does not depend on the frame rate");

        double end;
        foreach(double damping in new[]{1.0,1.8}) {
            double up=Peak(new SpringParams(0.5,damping),0,100,out end);Check(up<=100&&end==100,"damping "+F(damping)+" does not overshoot upwards");
            double down=Peak(new SpringParams(0.5,damping),100,0,out end);Check(down>=0&&end==0,"damping "+F(damping)+" does not overshoot downwards");
        }
        foreach(var p in new[]{SpringParams.Bouncy,SpringParams.Snappy,SpringParams.Interactive}) {
            double peak=Peak(p,0,100,out end),theory=100+100*Math.Exp(-Math.PI*p.Damping/Math.Sqrt(1-p.Damping*p.Damping));
            Check(peak>100&&Math.Abs(peak-theory)<0.05&&end==100,"damping "+F(p.Damping)+" overshoots to "+F(peak)+" (theory "+F(theory)+")");
        }
        Check(Peak(SpringParams.Bouncy,100,0,out end)<0,"a bouncy spring towards zero goes negative (so the Width clamp matters)");

        var moving=new Spring(0,SpringParams.Smooth);moving.Retarget(100);for(int i=0;i<8;i++)moving.Step(1.0/60);
        double value=moving.Value,speed=moving.Velocity;moving.Retarget(-50);
        Check(speed>100&&moving.Value==value&&moving.Velocity==speed&&moving.Target==-50&&!moving.Resting,"retarget keeps position and velocity ("+F(speed)+" units/s)");
        moving.Step(1e-6);Check(Math.Abs((moving.Value-value)/1e-6-speed)<speed*0.01,"motion continues with the same velocity right after retarget");
        value=moving.Value;speed=moving.Velocity;moving.Params=SpringParams.Bouncy;
        Check(moving.Value==value&&moving.Velocity==speed,"changing parameters keeps position and velocity");
        moving.Step(1e-6);Check(Math.Abs((moving.Value-value)/1e-6-speed)<Math.Abs(speed)*0.01,"velocity is continuous across a parameter change");

        foreach(var p in new[]{SpringParams.Smooth,SpringParams.Snappy,SpringParams.Bouncy,SpringParams.Interactive}) {
            var s=new Spring(0,p);s.Retarget(300);int frames=0;while(frames<1000&&s.Step(1.0/60))frames++;
            Check(frames>3&&frames<120&&s.Value==300&&s.Velocity==0&&s.Resting&&!s.Step(1.0/60),"spring "+F(p.Response)+"/"+F(p.Damping)+" settles exactly on target after "+frames+" frames at 60 Hz");
        }
        var fine=new Spring(0,SpringParams.Smooth){Epsilon=0.001};var coarse=new Spring(0,SpringParams.Smooth){Epsilon=1};
        fine.Retarget(100);coarse.Retarget(100);int fineFrames=0,coarseFrames=0;while(fine.Step(1.0/60))fineFrames++;while(coarse.Step(1.0/60))coarseFrames++;
        Check(coarseFrames<fineFrames,"a larger rest epsilon settles sooner ("+coarseFrames+" < "+fineFrames+")");
        Reject<ArgumentOutOfRangeException>(()=>fine.Epsilon=0,"zero epsilon is rejected");
        fine.SetImmediate(7);Check(fine.Value==7&&fine.Target==7&&fine.Velocity==0&&fine.Resting,"SetImmediate stops the motion");
        var none=new Spring(0,default(SpringParams));none.Retarget(5);Check(!none.Step(0.01)&&none.Value==5,"zero response snaps instead of dividing by zero");
        var undamped=new Spring(0,new SpringParams(0.5,0));undamped.Retarget(100);int count=0;while(count<6000&&undamped.Step(1.0/60))count++;
        Check(count<6000&&undamped.Value==100,"zero damping is limited so the spring still settles ("+F(count/60.0)+" s)");
        var odd=new Spring(0,SpringParams.Smooth);odd.Retarget(10);Check(odd.Step(double.NaN)&&odd.Value==0&&odd.Step(-1)&&odd.Value==0,"NaN and negative time steps are ignored");
        odd.Step(double.PositiveInfinity);Check(odd.Resting&&odd.Value==10,"an enormous time step lands on the target");
    }

    static void Driver(Window window,Canvas canvas) {
        Motion.Reduced=true;
        var still=new TranslateTransform();int calls=0;
        Motion.To(still,X,40,SpringParams.Smooth,()=>calls++);
        Check(still.X==40&&calls==1&&!Motion.Ticking&&Motion.ActiveCount==0,"Reduced: To sets at once and calls completed synchronously");
        Motion.From(still,X,-10,25,SpringParams.Bouncy,()=>calls++);
        Check(still.X==25&&calls==2&&!Motion.Ticking,"Reduced: From goes straight to the destination");
        still.BeginAnimation(X,new DoubleAnimation(0,500,TimeSpan.FromSeconds(20)));
        Motion.To(still,X,3,SpringParams.Smooth);Check(still.X==3&&!still.HasAnimatedProperties,"Reduced: a running WPF animation is cleared");
        Motion.Reduced=false;

        var box=new Border{Width=50,Height=20,Background=Brushes.Red,Opacity=0};var move=new TranslateTransform();var scale=new ScaleTransform();
        box.RenderTransform=new TransformGroup{Children=new TransformCollection{scale,move}};canvas.Children.Add(box);Pump(50);
        var path=Record(move);int done=0,doneFade=0,doneScale=0;var watch=Stopwatch.StartNew();double seconds=0;
        Motion.To(move,X,200,SpringParams.Smooth,()=>{done++;seconds=watch.Elapsed.TotalSeconds;});
        Motion.To(box,Fade,1,SpringParams.Smooth,()=>doneFade++);
        Motion.To(scale,ScaleTransform.ScaleXProperty,1.2,SpringParams.Snappy,()=>doneScale++);
        Check(Motion.Ticking&&Motion.ActiveCount==3&&move.X==0&&done==0,"three springs share one running loop and start from the current value");
        Check(Wait(()=>done==1&&doneFade==1&&doneScale==1),"UIElement, TranslateTransform and ScaleTransform targets all complete");
        Check(move.X==200&&box.Opacity==1&&scale.ScaleX==1.2,"all three land exactly on their targets");
        Check(path.Count>10&&path.Zip(path.Skip(1),(a,b)=>b>=a).All(ok=>ok),"movement was animated over "+path.Count+" frames, monotonically at damping 1");
        Check(seconds>0.25&&seconds<2,"Smooth took "+F(seconds)+" s of real time");
        Check(Idle(),"loop unsubscribes when everything has settled");
        int frames=Motion.Frames;Pump(300);Check(Motion.Frames==frames&&done==1&&doneFade==1,"zero idle work: no frames after settling, completed ran once");

        // Velocity-preserving retarget through the driver.
        Motion.Set(move,X,0);int first=0,second=0;
        Motion.To(move,X,200,SpringParams.Smooth,()=>first++);
        Check(Wait(()=>move.X>60),"spring is under way");
        double at=move.X;path.Clear();Motion.To(move,X,0,SpringParams.Smooth,()=>second++);
        Check(move.X==at,"retarget does not jump");
        Check(Wait(()=>second==1)&&move.X==0,"retargeted spring reaches the new target");
        Check(path.Max()>at+3,"momentum carries on after retarget ("+F(at)+" -> peak "+F(path.Max())+")");
        Check(first==0,"the superseded completed callback is dropped");

        Motion.Set(move,X,0);int aim=0;
        EventHandler chase=(s,e)=>Motion.To(move,X,300+(aim++%2)*0.001,SpringParams.Smooth);
        CompositionTarget.Rendering+=chase;Pump(900);CompositionTarget.Rendering-=chase;
        Check(aim>10&&move.X>290,"retargeting every frame ("+aim+" times) does not slow the spring down (x = "+F(move.X)+")");
        Check(Idle(),"loop stops after the chase");

        // Takes over from WPF animations, starting at the visible value.
        box.BeginAnimation(Fade,new DoubleAnimation(0,1,TimeSpan.FromSeconds(4)));Pump(500);
        double visible=box.Opacity;Motion.To(box,Fade,0.9,SpringParams.Smooth);
        Check(visible>0.02&&visible<0.6&&Math.Abs(box.Opacity-visible)<0.03&&!box.HasAnimatedProperties,"BeginAnimation on a UIElement is replaced from its visible value "+F(visible));
        Check(Idle()&&box.Opacity==0.9,"and the spring finishes the job");
        move.BeginAnimation(X,new DoubleAnimation(0,50,TimeSpan.FromMilliseconds(1)));Pump(100);
        Check(move.X==50&&move.HasAnimatedProperties,"a held animation is in place on the transform");
        Motion.To(move,X,80,SpringParams.Snappy);Check(move.X==50&&!move.HasAnimatedProperties,"HoldEnd on an Animatable is cleared without a jump");
        Check(Idle()&&move.X==80,"Animatable target reaches 80");
        var story=new Storyboard();var fadeOut=new DoubleAnimation(0.3,TimeSpan.FromMilliseconds(1));Storyboard.SetTarget(fadeOut,box);Storyboard.SetTargetProperty(fadeOut,new PropertyPath(Fade));story.Children.Add(fadeOut);
        story.Begin(canvas,true);Pump(100);Check(Math.Abs(box.Opacity-0.3)<1e-9&&box.HasAnimatedProperties,"storyboard holds the value");
        Motion.To(box,Fade,1,SpringParams.Snappy);Check(Idle()&&box.Opacity==1&&!box.HasAnimatedProperties,"a held storyboard is overridden too");

        int cancelled=0;Motion.Set(move,X,0);Motion.To(move,X,100,SpringParams.Smooth,()=>cancelled++);Wait(()=>move.X>10);
        Motion.Set(move,X,7);Check(move.X==7&&Motion.ActiveCount==0&&!Motion.Ticking,"Set cancels the spring and unsubscribes at once");
        Pump(200);Check(move.X==7&&cancelled==0,"a cancelled spring neither moves nor completes");

        path.Clear();int fromDone=0;Motion.From(move,X,-120,60,SpringParams.Snappy,()=>fromDone++);
        Check(move.X==-120,"From starts at the explicit value");
        Check(Wait(()=>fromDone==1)&&move.X==60&&path[0]==-120&&path.Min()==-120,"From travels from there to the destination");

        int chain=0;Motion.To(move,X,0,SpringParams.Interactive,()=>{chain++;Motion.To(move,X,30,SpringParams.Interactive,()=>chain++);});
        Check(Wait(()=>chain==2)&&move.X==30&&Idle(),"completed may start the next animation");
        int already=0;Motion.To(move,X,30,SpringParams.Smooth,()=>already++);
        Check(already==0&&Wait(()=>already==1)&&Idle(),"already on target: completed still arrives, asynchronously");

        var left=new TranslateTransform();var right=new TranslateTransform();int cross=0;
        Motion.To(left,X,50,SpringParams.Interactive,()=>{cross++;Motion.Set(right,X,0);});
        Motion.To(right,X,50,SpringParams.Interactive,()=>{cross++;Motion.Set(left,X,0);});
        Check(Idle(),"paired springs finish");Pump(100);Check(cross==1,"a callback that cancels another spring also drops its pending callback");

        Motion.Set(move,X,0);double before=double.NaN,after=double.NaN;
        EventHandler stall=(s,e)=>{if(double.IsNaN(before)){if(move.X>5){before=move.X;Thread.Sleep(600);}}else if(double.IsNaN(after))after=move.X;};
        move.Changed+=stall;Motion.To(move,X,100,SpringParams.Smooth);
        Check(Idle()&&move.X==100,"spring survives a 600 ms stall of the UI thread");move.Changed-=stall;
        Check(after>before&&after-before<=32&&after<90,"the stall step is clamped ("+F(before)+" -> "+F(after)+", not straight to 100)");

        // Auto and non-negative sizes.
        var auto=new Border{Child=new Border{Width=80,Height=10}};canvas.Children.Add(auto);Pump(80);
        Check(double.IsNaN(auto.Width)&&auto.ActualWidth==80,"fixture: automatic width");
        var widths=new List<double>();var descriptor=System.ComponentModel.DependencyPropertyDescriptor.FromProperty(Wide,typeof(Border));
        EventHandler note=(s,e)=>widths.Add(auto.Width);descriptor.AddValueChanged(auto,note);
        Motion.To(auto,Wide,200,SpringParams.Snappy);Check(auto.Width==80,"Auto width starts from the laid out size");
        Check(Idle()&&auto.Width==200,"width reaches 200");
        Motion.To(auto,Wide,double.NaN,SpringParams.Snappy);Check(double.IsNaN(auto.Width)&&!Motion.Ticking,"animating to Auto sets it immediately");
        widths.Clear();Motion.From(auto,Wide,100,0,SpringParams.Bouncy);
        Check(Idle()&&auto.Width==0&&widths.All(w=>double.IsNaN(w)||w>=0)&&widths.Count(w=>w==0)>1,"bouncy width towards 0 is clamped, not thrown");
        descriptor.RemoveValueChanged(auto,note);

        Reject<ArgumentException>(()=>Motion.To(box,UIElement.VisibilityProperty,1,SpringParams.Smooth),"non-double property is rejected");
        Reject<ArgumentException>(()=>Motion.To(box,Wide,-5,SpringParams.Smooth),"invalid destination is rejected at the call");
        Reject<ArgumentNullException>(()=>Motion.To(null,X,1,SpringParams.Smooth),"null target is rejected");
        var frozen=new TranslateTransform();frozen.Freeze();
        Reject<InvalidOperationException>(()=>Motion.To(frozen,X,10,SpringParams.Smooth),"a frozen transform fails at the call");
        Check(Motion.ActiveCount==0&&!Motion.Ticking,"rejected calls leave nothing behind");

        Exception caught=null;DispatcherUnhandledExceptionEventHandler handler=(s,e)=>{caught=e.Exception;e.Handled=true;};
        Dispatcher.CurrentDispatcher.UnhandledException+=handler;
        Motion.To(move,X,0,SpringParams.Interactive,()=>{throw new InvalidOperationException("boom");});
        Check(Wait(()=>caught!=null)&&caught.Message=="boom","an exception in completed reaches the dispatcher handler");
        Dispatcher.CurrentDispatcher.UnhandledException-=handler;
        int later=0;Motion.To(move,X,40,SpringParams.Interactive,()=>later++);Check(Wait(()=>later==1)&&move.X==40&&Idle(),"the loop keeps working afterwards");

        Motion.To(move,X,200,SpringParams.Smooth);Wait(()=>move.X>50);Motion.Reduced=true;
        Check(Idle()&&move.X==200,"switching Reduced on mid-flight finishes the motion");Motion.Reduced=false;

        window.WindowState=WindowState.Minimized;Pump(300);int minimized=0;
        Motion.To(move,X,0,SpringParams.Snappy,()=>minimized++);
        Check(Wait(()=>minimized==1)&&move.X==0&&Idle(),"springs still finish while the window is minimized");
        window.WindowState=WindowState.Normal;Pump(100);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference[] Transients(bool cancel) {
        var move=new TranslateTransform();var box=new Border();int done=0;
        Motion.To(move,X,50,SpringParams.Interactive,()=>{done++;move.Y=1;}); // the callback captures its target
        Motion.To(box,Fade,0,SpringParams.Interactive);
        if(cancel) {Motion.Set(move,X,0);Motion.Set(box,Fade,1);}
        else Check(Wait(()=>done==1)&&Idle(),"transient targets finish");
        return new[]{new WeakReference(move),new WeakReference(box)};
    }
    static void Leaks() {
        foreach(bool cancel in new[]{false,true}) {
            var references=Transients(cancel);Pump(200);GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
            Check(references.All(r=>!r.IsAlive),cancel?"cancelled targets can be collected":"settled targets can be collected");
        }
    }

    static void Easing() {
        var all=new[]{SpringParams.Smooth,SpringParams.Snappy,SpringParams.Bouncy,SpringParams.Interactive,new SpringParams(0.5,2.0),new SpringParams(0.5,0.999),new SpringParams(0.4,0.1)};
        foreach(var p in all) {
            var ease=new SpringEase(p);double seconds=SpringEase.SettleTime(p).TotalSeconds,worst=0,tail=0,peak=0;bool monotone=true;double last=0;
            var spring=new Spring(0,p){Epsilon=1e-12};spring.Retarget(1);
            for(int i=1;i<=500;i++) {
                spring.Step(seconds/500);double y=ease.Ease(i/500.0);
                worst=Math.Max(worst,Math.Abs(y-spring.Value));peak=Math.Max(peak,y);if(y<last-1e-9)monotone=false;last=y;
            }
            for(int i=0;i<2000;i++) {spring.Step(0.002);tail=Math.Max(tail,Math.Abs(spring.Value-1));}
            string id="SpringEase "+F(p.Response)+"/"+F(p.Damping)+" ";
            Check(ease.Ease(0)==0&&ease.Ease(1)==1,id+"starts at 0 and ends exactly at 1");
            Check(worst<=0.0011&&Math.Abs(ease.Ease(0.999999)-1)<0.0001,id+"follows the spring without a final jump (max difference "+worst.ToString("0.0e0")+")");
            Check(tail<=0.001&&seconds>0,id+"stays within 0.1% after SettleTime = "+F(seconds)+" s");
            // At 0.999 the theoretical overshoot is about 1e-30: indistinguishable from none.
            if(p.Damping>0.99)Check(monotone&&peak<=1+1e-9,id+"never overshoots");else Check(peak>1,id+"overshoots to "+F(peak));
        }
        Check(SpringEase.SettleTime(default(SpringParams))==TimeSpan.Zero&&new SpringEase(default(SpringParams)).Ease(0.01)==1,"zero response means no duration");
        var bouncy=new SpringEase(SpringParams.Bouncy);IEasingFunction face=bouncy;double expected=face.Ease(0.25);bool same=true;
        foreach(EasingMode mode in new[]{EasingMode.EaseIn,EasingMode.EaseOut,EasingMode.EaseInOut}) {bouncy.EasingMode=mode;same&=face.Ease(0.25)==expected&&bouncy.Ease(0.25)==expected;}
        Check(same&&expected>0.5,"EasingMode does not change the curve seen by animations ("+F(expected)+" at t = 0.25)");
        bouncy.EasingMode=EasingMode.EaseOut;Check(Math.Abs(((EasingFunctionBase)bouncy).Ease(0.25)-expected)<1e-12,"a base-class reference gets the same curve in the default mode");
        var clone=(SpringEase)bouncy.Clone();bouncy.Freeze();
        Check(clone.Response==0.45&&clone.Damping==0.70&&bouncy.IsFrozen&&((IEasingFunction)bouncy).Ease(0.25)==expected,"SpringEase clones and freezes");

        var move=new TranslateTransform();
        var timeline=new DoubleAnimation(0,100,TimeSpan.FromSeconds(10)){EasingFunction=new SpringEase(SpringParams.Bouncy){EasingMode=EasingMode.EaseInOut}};
        var clock=timeline.CreateClock();move.ApplyAnimationClock(X,clock);Pump(60);clock.Controller.Pause();
        clock.Controller.SeekAlignedToLastTick(TimeSpan.FromSeconds(2.5),TimeSeekOrigin.BeginTime);
        Check(Math.Abs(move.X-100*expected)<1e-6,"a WPF DoubleAnimation evaluates the spring curve ("+F(move.X)+")");
        move.ApplyAnimationClock(X,null);
    }

    // The same route the installer takes: XmlDocument -> XamlReader, storyboards inside a control template.
    static void Xaml() {
        string duration=SpringEase.SettleTime(SpringParams.Snappy).ToString("c");
        string xaml=@"<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' xmlns:m='urn:forts-setup'
 Width='200' Height='100' Left='-20000' Top='-20000' WindowStartupLocation='Manual' ShowInTaskbar='False' ShowActivated='False'>
 <Window.Resources>
  <m:SpringEase x:Key='Ease' Response='0.38' Damping='0.86'/>
  <Style x:Key='Switch' TargetType='CheckBox'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>
   <Grid Width='42' Height='24'><Ellipse x:Name='Knob' Width='20' Height='20' Fill='Red'><Ellipse.RenderTransform><TranslateTransform x:Name='Slide'/></Ellipse.RenderTransform></Ellipse></Grid>
   <ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Trigger.EnterActions><BeginStoryboard><Storyboard>
    <DoubleAnimation Storyboard.TargetName='Slide' Storyboard.TargetProperty='X' To='18' Duration='{SPRING}' EasingFunction='{StaticResource Ease}'/>
   </Storyboard></BeginStoryboard></Trigger.EnterActions></Trigger></ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter></Style>
 </Window.Resources>
 <CheckBox x:Name='Box' Style='{StaticResource Switch}'/>
</Window>".Replace("{SPRING}",duration);
        var xml=new XmlDocument();xml.LoadXml(xaml);Window window;
        using(var reader=new XmlNodeReader(xml))window=(Window)XamlReader.Load(reader);
        var ease=(SpringEase)window.Resources["Ease"];
        Check(ease.Response==0.38&&ease.Damping==0.86,"XAML resolves urn:forts-setup SpringEase with its properties");
        window.Show();Pump(100);var box=(CheckBox)window.FindName("Box");var knob=(Ellipse)box.Template.FindName("Knob",box);
        var slide=(TranslateTransform)knob.RenderTransform;double middle=0;var watch=Stopwatch.StartNew();
        box.IsChecked=true;Check(Wait(()=>{slide=(TranslateTransform)knob.RenderTransform;if(slide.X>0.5&&slide.X<17)middle=slide.X;return watch.ElapsedMilliseconds>900;}),"template storyboard ran for "+duration);
        slide=(TranslateTransform)knob.RenderTransform;
        Check(middle>0&&Math.Abs(slide.X-18)<1e-9,"template storyboard with SpringEase passes through "+F(middle)+" and ends exactly at 18");
        window.Close();
    }

    [STAThread] static int Main() {
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        try {
            Mathematics();
            var early=new TranslateTransform();int done=0;
            Motion.To(early,X,10,SpringParams.Interactive,()=>done++);
            Check(Wait(()=>done==1)&&early.X==10&&Idle(),"the driver runs even before any window exists");
            var canvas=new Canvas();
            var window=new Window{Content=canvas,Width=300,Height=200,Left=-20000,Top=-20000,WindowStartupLocation=WindowStartupLocation.Manual,ShowInTaskbar=false,ShowActivated=false};
            window.Show();Pump(150);
            Driver(window,canvas);
            Leaks();
            Easing();
            Xaml();
            window.Close();
            Console.WriteLine(checks+" MOTION CHECKS PASSED");return 0;
        } catch(Exception e){Console.Error.WriteLine("FAILED after "+checks+" checks: "+e);return 1;}
        finally{app.Shutdown();}
    }
}
