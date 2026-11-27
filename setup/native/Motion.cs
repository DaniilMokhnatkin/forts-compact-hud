using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Slot=System.Tuple<System.Windows.DependencyObject,System.Windows.DependencyProperty>;

// XAML: xmlns:m="urn:forts-setup" finds SpringEase whatever the executable is called.
[assembly:System.Windows.Markup.XmlnsDefinition("urn:forts-setup","FortsSetup")]

namespace FortsSetup {
    // Apple's spring parameters (WWDC23 "Animate with springs"): mass 1, omega = 2*pi/Response, zeta = Damping.
    public struct SpringParams {
        public double Response; // seconds, the perceived duration; <= 0 means no animation
        public double Damping;  // damping fraction: 1 = no overshoot, < 1 = bounce
        public SpringParams(double response,double damping) {Response=response;Damping=damping;}
        public static readonly SpringParams Smooth=new SpringParams(0.50,1.00);
        public static readonly SpringParams Snappy=new SpringParams(0.38,0.86);
        public static readonly SpringParams Bouncy=new SpringParams(0.45,0.70);
        public static readonly SpringParams Interactive=new SpringParams(0.15,0.86);
    }

    // Analytic damped oscillator. The state is the offset and velocity at the last retarget plus the time since,
    // so the motion does not depend on the frame rate, and retargeting keeps position and velocity.
    public sealed class Spring {
        const double MinDamping=0.05; // an undamped spring would never come to rest
        SpringParams parameters;
        double position,speed,goal,x0,v0,time,epsilon=0.001;
        bool resting=true;
        public Spring():this(0,SpringParams.Smooth) {}
        public Spring(double value,SpringParams p) {parameters=p;SetImmediate(value);}
        public double Value {get{return position;}}
        public double Velocity {get{return speed;}} // units per second
        public double Target {get{return goal;}}
        public bool Resting {get{return resting;}}
        // Rest threshold in value units; the velocity threshold is Epsilon*omega.
        public double Epsilon {get{return epsilon;}set{if(!(value>0))throw new ArgumentOutOfRangeException("value");epsilon=value;}}
        public SpringParams Params {get{return parameters;}set{if(value.Response==parameters.Response&&value.Damping==parameters.Damping)return;Rebase();parameters=value;}}
        public void Retarget(double target) {
            if(!Finite(target)) {SetImmediate(target);return;}
            if(target==goal)return;
            Rebase();goal=target;x0=position-goal;resting=false;
        }
        public void SetImmediate(double value) {position=goal=value;speed=x0=v0=time=0;resting=true;}
        // Advances the motion. Returns false once settled; the value is then exactly the target.
        public bool Step(double dtSeconds) {
            if(resting)return false;
            if(Instant(parameters)) {SetImmediate(goal);return false;}
            if(dtSeconds>0)time+=Math.Min(dtSeconds,3600);
            double x,v;Solve(parameters,x0,v0,time,out x,out v);
            // Written so that a NaN also ends the motion instead of spinning forever.
            if(!(Math.Abs(x)>=epsilon||Math.Abs(v)>=epsilon*2*Math.PI/parameters.Response)) {SetImmediate(goal);return false;}
            position=goal+x;speed=v;return true;
        }
        void Rebase() {x0=position-goal;v0=speed;time=0;}
        internal static bool Finite(double value) {return !double.IsNaN(value)&&!double.IsInfinity(value);}
        internal static bool Instant(SpringParams p) {return !(p.Response>0)||double.IsInfinity(p.Response);}
        internal static double Zeta(SpringParams p) {return p.Damping>=MinDamping?Math.Min(p.Damping,100):MinDamping;}
        // Offset from the target and its derivative, t seconds after starting at offset x0 with velocity v0.
        internal static void Solve(SpringParams p,double x0,double v0,double t,out double x,out double v) {
            double w=2*Math.PI/p.Response,z=Zeta(p);
            if(z<0.9999) { // under-damped
                double wd=w*Math.Sqrt(1-z*z),e=Math.Exp(-z*w*t),b=(v0+z*w*x0)/wd,c=Math.Cos(wd*t),s=Math.Sin(wd*t);
                x=e*(x0*c+b*s);v=e*(-z*w*(x0*c+b*s)+wd*(b*c-x0*s));
            } else if(z<=1.0001) { // critically damped
                double e=Math.Exp(-w*t),b=v0+w*x0;
                x=e*(x0+b*t);v=e*(b-w*(x0+b*t));
            } else { // over-damped; r1 = -w*(z-s) written without cancellation
                double s=Math.Sqrt(z*z-1),r1=-w/(z+s),r2=-w*(z+s),c2=(v0-r1*x0)/(r2-r1),c1=x0-c2,e1=Math.Exp(r1*t),e2=Math.Exp(r2*t);
                x=c1*e1+c2*e2;v=c1*r1*e1+c2*r2*e2;
            }
        }
    }

    // Drives double dependency properties with springs from one shared CompositionTarget.Rendering loop,
    // one spring per (target, property). UI thread only. The driven value becomes the property's local value.
    // completed runs once when the spring settles; a later To, From or Set on the same property drops it.
    public static class Motion {
        public static bool Reduced;
        const double MaxStep=1.0/15; // a stalled UI thread must not teleport the animation
        sealed class Entry {public Spring Spring;public Action Completed;public double Last,Written;public bool Settled;}
        static readonly Dictionary<Slot,Entry> entries=new Dictionary<Slot,Entry>();
        static readonly Stopwatch clock=Stopwatch.StartNew();
        static bool ticking;
        // For tests.
        internal static bool Ticking {get{return ticking;}}
        internal static int ActiveCount {get{return entries.Count;}}
        internal static int Frames {get;private set;}

        public static void To(DependencyObject target,DependencyProperty property,double value,SpringParams p,Action completed=null) {
            Validate(target,property,value);
            double current=Current(target,property);
            // Nothing to interpolate: reduced motion, or an endpoint such as an Auto (NaN) size.
            if(Reduced||Spring.Instant(p)||!Spring.Finite(value)||!Spring.Finite(current)) {Set(target,property,value);if(completed!=null)completed();return;}
            var slot=new Slot(target,property);
            Entry old;entries.TryGetValue(slot,out old);
            // Velocity carries over only while nobody else has changed the property since our last frame.
            // Last is kept as well, so retargeting on every mouse move does not slow the motion down.
            bool carry=old!=null&&!old.Settled&&current==old.Written;
            var entry=new Entry{Spring=carry?old.Spring:new Spring(current,p),Last=carry?old.Last:clock.Elapsed.TotalSeconds,Completed=completed};
            entry.Spring.Params=p;
            // Relative to the travel, so pixels and 0..1 fractions both end without a visible jump.
            entry.Spring.Epsilon=Math.Max(0.0002,Math.Min(0.05,Math.Abs(value-current)*0.001));
            entry.Spring.Retarget(value);
            ClearAnimation(target,property);
            entries[slot]=entry;
            try {Write(slot,entry);} catch {entries.Remove(slot);throw;}
            if(!ticking) {ticking=true;CompositionTarget.Rendering+=Tick;}
        }
        // Cancels the spring and any WPF animation, then sets the value.
        public static void Set(DependencyObject target,DependencyProperty property,double value) {
            Validate(target,property,value);
            entries.Remove(new Slot(target,property));
            ClearAnimation(target,property);
            target.SetValue(property,value);
            StopIfIdle();
        }
        // Starts at rest from an explicit value.
        public static void From(DependencyObject target,DependencyProperty property,double from,double to,SpringParams p,Action completed=null) {
            Validate(target,property,to);
            Set(target,property,Reduced?to:from);
            To(target,property,to,p,completed);
        }

        static void Validate(DependencyObject target,DependencyProperty property,double value) {
            if(target==null)throw new ArgumentNullException("target");
            if(property==null)throw new ArgumentNullException("property");
            if(property.PropertyType!=typeof(double))throw new ArgumentException("Motion анимирует только свойства типа double: "+property.Name,"property");
            if(!property.IsValidValue(value))throw new ArgumentException("Недопустимое значение свойства "+property.Name+": "+value,"value");
            target.VerifyAccess();
        }
        // The visible value, including a running WPF animation.
        static double Current(DependencyObject target,DependencyProperty property) {
            double current=(double)target.GetValue(property);
            var element=target as FrameworkElement;
            if(double.IsNaN(current)&&element!=null) { // Auto size: start from the laid out size
                if(property==FrameworkElement.WidthProperty)return element.ActualWidth;
                if(property==FrameworkElement.HeightProperty)return element.ActualHeight;
            }
            return current;
        }
        static void ClearAnimation(DependencyObject target,DependencyProperty property) {
            var animatable=target as IAnimatable;if(animatable!=null)animatable.BeginAnimation(property,null);
        }
        static void Write(Slot slot,Entry entry) {
            double value=entry.Spring.Value;
            // Overshoot can leave the valid range (a negative Width throws): clamp at zero.
            if(!slot.Item2.IsValidValue(value)) {if(value<0&&slot.Item2.IsValidValue(0.0))value=0;else return;}
            entry.Written=value;
            slot.Item1.SetValue(slot.Item2,value);
            entry.Written=(double)slot.Item1.GetValue(slot.Item2); // after coercion
        }
        static void Tick(object sender,EventArgs e) {
            Frames++;
            double now=clock.Elapsed.TotalSeconds;
            foreach(var pair in new List<KeyValuePair<Slot,Entry>>(entries)) {
                Entry entry=pair.Value;
                // A property-changed handler may have retargeted or cancelled it during this loop.
                if(entry.Settled||!Owns(pair.Key,entry))continue;
                double dt=Math.Min(now-entry.Last,MaxStep);entry.Last=now;
                if(Reduced)entry.Spring.SetImmediate(entry.Spring.Target);
                bool moving=entry.Spring.Step(dt);
                try {Write(pair.Key,entry);}
                catch(Exception error) {Trace.WriteLine("Motion "+pair.Key.Item2.Name+": "+error.Message);entries.Remove(pair.Key);continue;}
                if(!moving)Finish(pair.Key,entry);
            }
            StopIfIdle();
        }
        static bool Owns(Slot slot,Entry entry) {Entry live;return entries.TryGetValue(slot,out live)&&live==entry;}
        // The callback runs after the render pass (it may open a dialog or throw), and only if nothing replaced
        // the spring in the meantime, including another callback from the same frame.
        static void Finish(Slot slot,Entry entry) {
            if(!Owns(slot,entry))return;
            if(entry.Completed==null) {entries.Remove(slot);return;}
            entry.Settled=true;
            slot.Item1.Dispatcher.BeginInvoke(DispatcherPriority.Normal,new Action(()=>{
                if(!Owns(slot,entry))return;
                entries.Remove(slot);entry.Completed();
            }));
        }
        // No subscription while nothing moves: zero idle work. Settled entries are removed, so targets can be collected.
        static void StopIfIdle() {
            if(!ticking)return;
            foreach(var entry in entries.Values)if(!entry.Settled)return;
            CompositionTarget.Rendering-=Tick;ticking=false;
        }
    }

    // A spring released from rest, as an easing for XAML storyboards. Give the animation
    // Duration = SettleTime(...) so that Response keeps its meaning. EasingMode is ignored.
    public sealed class SpringEase:EasingFunctionBase,IEasingFunction {
        const double Threshold=0.001; // of the travel
        public static readonly DependencyProperty ResponseProperty=DependencyProperty.Register("Response",typeof(double),typeof(SpringEase),new PropertyMetadata(0.50));
        public static readonly DependencyProperty DampingProperty=DependencyProperty.Register("Damping",typeof(double),typeof(SpringEase),new PropertyMetadata(1.00));
        public SpringEase() {}
        public SpringEase(SpringParams p) {Response=p.Response;Damping=p.Damping;}
        public double Response {get{return (double)GetValue(ResponseProperty);}set{SetValue(ResponseProperty,value);}}
        public double Damping {get{return (double)GetValue(DampingProperty);}set{SetValue(DampingProperty,value);}}
        // Time after which the spring stays within 0.1% of its target, rounded up to a millisecond.
        public static TimeSpan SettleTime(SpringParams p) {
            if(Spring.Instant(p))return TimeSpan.Zero;
            double low=0,high=p.Response;
            while(Envelope(p,high)>Threshold&&high<p.Response*1000)high*=2;
            for(int i=0;i<40;i++) {double mid=(low+high)/2;if(Envelope(p,mid)>Threshold)low=mid;else high=mid;}
            return TimeSpan.FromMilliseconds(Math.Ceiling(high*1000));
        }
        // Decreasing upper bound of |offset|/travel for a spring released from rest.
        static double Envelope(SpringParams p,double t) {
            double z=Spring.Zeta(p),w=2*Math.PI/p.Response;
            if(z>1.0001) {double x,v;Spring.Solve(p,1,0,t,out x,out v);return x;}
            double decay=Math.Min(z,1)*w*t,bound=1+decay;
            if(z<0.9999)bound=Math.Min(bound,1/Math.Sqrt(1-z*z));
            return bound*Math.Exp(-decay);
        }
        double Curve(double t) {
            if(!(t>0))return 0;
            var p=new SpringParams(Response,Damping);
            if(t>=1||Spring.Instant(p))return 1;
            double seconds=SettleTime(p).TotalSeconds,x,v,rest,restSpeed;
            Spring.Solve(p,-1,0,t*seconds,out x,out v);
            Spring.Solve(p,-1,0,seconds,out rest,out restSpeed);
            // Spread the residual (< 0.1%) over the curve so that it ends exactly at 1 without a jump.
            return 1+x-rest*t;
        }
        // WPF animations call IEasingFunction.Ease, which this re-implements to bypass EasingMode.
        public new double Ease(double normalizedTime) {return Curve(normalizedTime);}
        // Reached only through a base-class reference: undo the default EaseOut mirroring.
        protected override double EaseInCore(double normalizedTime) {return EasingMode==EasingMode.EaseOut?1-Curve(1-normalizedTime):Curve(normalizedTime);}
        protected override Freezable CreateInstanceCore() {return new SpringEase();}
    }
}
