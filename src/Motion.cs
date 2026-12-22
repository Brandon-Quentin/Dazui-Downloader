using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using System.Linq;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Shapes;

namespace Qingzhou {
    internal static class Motion {
        public static bool Enabled => SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;
        public static double Clamp(double n) => Math.Max(0,Math.Min(1,n));
        public static double Ease(double n) { n=Clamp(n);return n*n*(3-2*n); }
        public static DoubleAnimation Tween(double a,double b,double ms) {
            return new DoubleAnimation(a,b,TimeSpan.FromMilliseconds(ms)){
                EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop
            };
        }
        public static void Arrive(FrameworkElement e,double dy,int duration=240) {
            if(!Enabled || e==null)return;
            var move=new TranslateTransform();
            e.RenderTransform=move;
            move.BeginAnimation(TranslateTransform.YProperty,Tween(dy,0,duration));
            e.BeginAnimation(UIElement.OpacityProperty,Tween(.28,1,duration));
        }
        public static SolidColorBrush Paint(string code) {
            var b=(SolidColorBrush)new BrushConverter().ConvertFromString(code);b.Freeze();return b;
        }
        public static Geometry Shape(string s) {
            var g=Geometry.Parse(s);g.Freeze();return g;
        }
        public static Pen Line(Brush b,double w) {
            var p=new Pen(b,w){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
            if(p.CanFreeze)p.Freeze();
            return p;
        }
    }

    // Local coordinates: positive x along the inclined pedal, positive y towards the floor.
    // The shoe pivots at the floor while the suspended pedal pivots at its top mount.
    // The dark play disc grows into the running surface. Both labels and the
    // pedal share a single reversible progress value without changing layout.
    public sealed class HeroFace : FrameworkElement {
        static DependencyProperty Flag(string name)=>DependencyProperty.Register(name,typeof(bool),typeof(HeroFace),
            new PropertyMetadata(false,(o,e)=>((HeroFace)o).Retarget(e.Property)));
        public static readonly DependencyProperty RunningProperty=Flag("Running"),HotProperty=Flag("Hot"),PressedProperty=Flag("Pressed");
        public static readonly DependencyProperty CaptionProperty=DependencyProperty.Register("Caption",typeof(object),typeof(HeroFace),
            new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty PedalProperty=DependencyProperty.Register("Pedal",typeof(double),typeof(HeroFace));
        static readonly DependencyProperty Progress=DependencyProperty.Register("Progress",typeof(double),typeof(HeroFace),
            new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender,(o,e)=>
                o.SetValue(PedalProperty,Motion.Ease(((double)e.NewValue-.26)/.46))));
        static readonly DependencyProperty FocusLevel=DependencyProperty.Register("FocusLevel",typeof(double),typeof(HeroFace),
            new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
        public bool Running {get=>(bool)GetValue(RunningProperty);set=>SetValue(RunningProperty,value);}
        public bool Hot {get=>(bool)GetValue(HotProperty);set=>SetValue(HotProperty,value);}
        public bool Pressed {get=>(bool)GetValue(PressedProperty);set=>SetValue(PressedProperty,value);}
        public object Caption {get=>GetValue(CaptionProperty);set=>SetValue(CaptionProperty,value);}
        public double Pedal=>(double)GetValue(PedalProperty);
        static readonly Brush lime=Motion.Paint("#C8F379"),ink=Motion.Paint("#182015"),slate=Motion.Paint("#21272A");
        static readonly Pen outline=Motion.Line(Motion.Paint("#586159"),1);
        static readonly Geometry play=Motion.Shape("M-6,-7.8 Q-6,-10.5 -3.4,-9 L9, -1.8 Q12,0 9,1.8 L-3.4,9 Q-6,10.5 -6,7.8 Z");
        static readonly Geometry retry=Motion.Shape("M7,-4 A8,8 0 1 1 0,-8 L-3,-11 M0,-8 L-3,-5");
        static readonly Pen arrow=Motion.Line(lime,2);
        FormattedText ready,paused,again,readyLight,againLight,pausedDark;
        double dpi;
        void Retarget(DependencyProperty property){
            if(property==RunningProperty){
                double end=Running?1:0;
                double from=(double)GetValue(Progress);
                BeginAnimation(Progress,null);
                SetValue(Progress,end);
                if(Motion.Enabled && IsLoaded && Math.Abs(end-from)>.001){
                    var anim=new DoubleAnimation(from,end,TimeSpan.FromMilliseconds((Running?390:340)*Math.Abs(end-from))){
                        EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut},FillBehavior=FillBehavior.Stop};
                    BeginAnimation(Progress,anim);
                }
            }else SurfaceMotion.To(this,FocusLevel,Pressed?-1:Hot?1:0,Pressed?130:260);
        }
        protected override void OnRender(DrawingContext dc){
            var scale=VisualTreeHelper.GetDpi(this);
            if(ready==null || dpi!=scale.PixelsPerDip){
                dpi=scale.PixelsPerDip;
                ready=SurfaceMotion.Text(this,"全部开始",17,ink,86,true);
                paused=SurfaceMotion.Text(this,"暂停",17,Brushes.White,86,true);
                again=SurfaceMotion.Text(this,"重试",17,ink,86,true);
                readyLight=SurfaceMotion.Text(this,"全部开始",17,Brushes.White,86,true);
                againLight=SurfaceMotion.Text(this,"重试",17,Brushes.White,86,true);
                pausedDark=SurfaceMotion.Text(this,"暂停",17,ink,86,true);
            }
            bool failed=Caption as string=="重试";
            double t=Motion.Clamp((double)GetValue(Progress)),hover=(double)GetValue(FocusLevel);
            double mid=ActualHeight/2,center=ActualWidth*.625,x=37;
            var shape=new RectangleGeometry(new Rect(RenderSize),24,24);
            dc.PushClip(shape);
            dc.DrawGeometry(lime,null,shape);
            double radius=21+1.7*hover+116*Motion.Ease((t-.10)/.90);
            // The label rolls under the expanding disc. Invert the glyphs
            // only inside the moving edge so they stay legible all the way.
            double roll=Motion.Ease((t-.26)/.48);
            void Labels(FormattedText from,FormattedText to){
                dc.PushClip(new RectangleGeometry(new Rect(center-44,mid-14,88,28)));
                if(roll<1)dc.DrawText(from,new Point(center-from.Width/2,mid-from.Height/2-27*roll));
                if(roll>0)dc.DrawText(to,new Point(center-to.Width/2-4,mid-to.Height/2+27*(1-roll)));
                dc.Pop();
            }
            if(t<.81)Labels(failed?again:ready,pausedDark);
            var disc=new EllipseGeometry(new Point(x,mid),radius,radius);
            dc.DrawGeometry(slate,null,disc);
            if(t>.14){
                dc.PushClip(disc);
                Labels(failed?againLight:readyLight,paused);
                dc.Pop();
            }
            double leave=Running?Motion.Ease(t/.26):Motion.Ease((t-.3)/.38);
            if(leave<1){
                dc.PushOpacity(1-leave);
                double size=(1+.05*hover)*(1-.6*leave);
                dc.PushTransform(new TranslateTransform(x+7*leave,mid));
                dc.PushTransform(new ScaleTransform(size,size));
                if(failed)dc.DrawGeometry(null,arrow,retry);
                else dc.DrawGeometry(lime,null,play);
                dc.Pop();dc.Pop();dc.Pop();
            }
            if(t>.58){
                dc.PushOpacity(Motion.Ease((t-.58)/.42));
                dc.DrawRoundedRectangle(null,outline,new Rect(.5,.5,ActualWidth-1,ActualHeight-1),23.5,23.5);
                dc.Pop();
            }
            dc.Pop();
        }
    }

    public sealed class Brake : FrameworkElement {
        public static readonly DependencyProperty TouchProperty=DependencyProperty.Register("Touch",typeof(bool),typeof(Brake),
            new PropertyMetadata(false,(o,e)=>((Brake)o).Approach((bool)e.NewValue)));
        public static readonly DependencyProperty ContactProperty=DependencyProperty.Register("Contact",typeof(double),typeof(Brake),
            new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly RoutedEvent SnappedEvent=EventManager.RegisterRoutedEvent("Snapped",RoutingStrategy.Bubble,typeof(RoutedEventHandler),typeof(Brake));
        public static readonly DependencyProperty PhaseProperty=DependencyProperty.Register("Phase",typeof(double),typeof(Brake),
            new FrameworkPropertyMetadata(-1d,FrameworkPropertyMetadataOptions.AffectsRender,(o,e)=>{
                var brake=(Brake)o;
                brake.flight?.InvalidateVisual();
                if(brake.HoldFace && (double)e.NewValue>=.84)brake.HoldFace=false;
                if(brake.Playing && (double)e.OldValue<Snap && (double)e.NewValue>=Snap)
                    brake.RaiseEvent(new RoutedEventArgs(SnappedEvent,brake));
            }));
        public static readonly DependencyProperty HoldFaceProperty=DependencyProperty.Register("HoldFace",typeof(bool),typeof(Brake));
        public bool HoldFace {get=>(bool)GetValue(HoldFaceProperty);private set=>SetValue(HoldFaceProperty,value);}
        public static readonly DependencyProperty PlayingProperty=DependencyProperty.Register("Playing",typeof(bool),typeof(Brake));
        public bool Touch {get=>(bool)GetValue(TouchProperty);set=>SetValue(TouchProperty,value);}
        public double Contact {get=>(double)GetValue(ContactProperty);set=>SetValue(ContactProperty,value);}
        public double Phase {get=>(double)GetValue(PhaseProperty);set=>SetValue(PhaseProperty,value);}
        public bool Playing {get=>(bool)GetValue(PlayingProperty);private set=>SetValue(PlayingProperty,value);}
        double approach;
        Path nextIcon;
        const int DurationMs=1600;
        const double Snap=.14, Release=Snap+.018, FadeStart=.825, Reveal=.86;
        // The pedal's two slots double as a pause symbol. A single silhouette
        // rotates around the planted heel, leaving daylight below the toe.
        static readonly Brush day=Motion.Paint("#14181D"),night=Motion.Paint("#EAEFF0"),
            green=Motion.Paint("#202B0F"),lit=Motion.Paint("#C8F379"),
            amber=Motion.Paint("#E77719"),warning=Motion.Paint("#FFBC42");
        static readonly Point pivot=new Point(81,9),mass=new Point(72,53),face=new Point(61,56);
        const double PadAngle=-43;
        static readonly Point contactEdge=face+new RotateTransform(PadAngle).Value.Transform(new Vector(17,0));
        static readonly Point heel=new Point(21,87);
        static readonly Geometry leg=Motion.Shape("M-10,-36 Q-10,-39 -7,-39 H7 Q10,-39 10,-36 V3 H-10Z");
        static readonly Geometry shoe=Motion.Shape("F0 M0,-3 L0,-22 Q0,-27 5,-27 H20 Q24,-27 27,-24 C36,-16 40,-19 52,-19 Q67,-19 67,-7 Q67,0 60,0 H4 Q0,0 0,-3Z M5,-8 H61 V-4 H5Z");
        static readonly Geometry mount=Motion.Shape("M69,0 H93 Q97,0 97,4 V10 H65 V4 Q65,0 69,0Z");
        const string cut="M75,27 L79,23 L83,28 L87,23 ";
        static readonly Geometry stub=Motion.Shape(cut+"V9 H75Z");
        static readonly Geometry arm=Motion.Shape(cut+"V42 Q87,48 81,54 L76,59 70,50 73,47 Q75,44 75,40Z");
        static readonly Geometry split=Motion.Shape(cut);
        static readonly Geometry impact=Motion.Shape("M61,19 L54,12 M59,29 L49,31 M94,27 L101,20");
        // Union the arm and pad before cutting both slots. Otherwise the
        // bottom of the arm can peek through the upper corner of a slot.
        static readonly Geometry lever=BuildLever();
        static Geometry BuildLever(){
            var pad=Motion.Shape("M-17,0 H17 Q23,0 23,6 V21 Q23,27 17,27 H-17 Q-23,27 -23,21 V6 Q-23,0 -17,0Z");
            var slots=Motion.Shape("M-12,5 H-4 V22 H-12Z M2,5 H10 V22 H2Z");
            var toPad=new Matrix();
            toPad.Translate(-face.X,-face.Y);
            toPad.Rotate(-PadAngle);
            var local=arm.Clone();
            local.Transform=new MatrixTransform(toPad);
            var solid=Geometry.Combine(local,pad,GeometryCombineMode.Union,null,.025,ToleranceType.Absolute);
            toPad.Invert();
            var result=Geometry.Combine(solid,slots,GeometryCombineMode.Exclude,new MatrixTransform(toPad),.025,ToleranceType.Absolute);
            result.Freeze();
            return result;
        }
        static readonly Pen spark=Motion.Line(warning,5);
        static readonly Pen halo=Motion.Line(Motion.Paint("#EBFFFFFF"),5);
        static readonly Pen breakLine=Motion.Line(Motion.Paint("#FFF5D6"),4),
            darkBreak=Motion.Line(Motion.Paint("#143D34"),4);
        static void DrawLever(DrawingContext c,Brush color,bool detached){
            c.DrawGeometry(color,detached?halo:null,lever);
        }
        // Only the broken part leaves the icon. Its origin is captured once, so scrolling
        // or reordering the task list cannot steer it while it is in flight.
        sealed class Flight : FrameworkElement {
            readonly Brake source;
            readonly Point start;
            readonly double unit;
            internal Flight(Brake source, Grid root){
                this.source=source;
                IsHitTestVisible=false;
                SnapsToDevicePixels=false;
                double size=Math.Min(source.ActualWidth,source.ActualHeight);
                unit=size/100;
                var p=new RotateTransform(-14,pivot.X,pivot.Y).Transform(mass);
                start=source.TranslatePoint(new Point((source.ActualWidth-size)/2+unit*(8+.86*p.X),
                    (source.ActualHeight-size)/2+unit*(8+.89*p.Y)),root);
                Grid.SetRowSpan(this,Math.Max(1,root.RowDefinitions.Count));
                Panel.SetZIndex(this,int.MaxValue);
                root.Children.Add(this);
            }
            protected override void OnRender(DrawingContext c){
                double s=(source.Phase-Release)*DurationMs/1000;
                if(s<0 || s>=1.34 || ActualWidth<40 || ActualHeight<40)return;
                // Time-based integration with short steps keeps wall contacts stable at low frame rates.
                double x=start.X,y=start.Y,vx=256,vy=78,spin=-415,angle=-14;
                double radius=unit*36;
                double gravity=Math.Max(1950,ActualHeight*2.65);
                for(double time=0;time<s;){
                    double dt=Math.Min(1.0/120,s-time);
                    time+=dt;
                    x+=vx*dt;
                    y+=(vy+.5*gravity*dt)*dt;
                    vy+=gravity*dt;
                    angle+=spin*dt;
                    if(x>ActualWidth-radius || x<radius){
                        x=Math.Max(radius,Math.Min(ActualWidth-radius,x));
                        vx*=-.56;
                        spin*=-.65;
                    }
                    if(y>=ActualHeight-radius && vy>0){
                        y=ActualHeight-radius;
                        vy=vy>90?-.34*vy:0;
                        vx*=.72;
                        spin*=.58;
                    }
                }
                double scale=unit*(1+.32*Motion.Ease(s/.115));
                c.PushOpacity(1-Motion.Ease((s-1.05)/.29));
                c.PushTransform(new TranslateTransform(x,y));
                c.PushTransform(new ScaleTransform(.86*scale,.89*scale));
                c.PushTransform(new RotateTransform(angle));
                c.PushTransform(new TranslateTransform(-mass.X,-mass.Y));
                DrawLever(c,amber,true);
                c.Pop();c.Pop();c.Pop();c.Pop();c.Pop();
            }
        }
        Flight flight;

        public Brake(){
            IsHitTestVisible=false;SnapsToDevicePixels=false;
            DataContextChanged+=(s,e)=>Stop();
            Unloaded+=(s,e)=>Stop();
        }
        internal void Stop(){
            if(!Playing)return;
            if(flight?.Parent is Grid root)root.Children.Remove(flight);
            flight=null;
            HoldFace=false;
            Playing=false;
            BeginAnimation(PhaseProperty,null);
            nextIcon?.BeginAnimation(OpacityProperty,null);
            nextIcon=null;
        }
        // The button and the window share a single clock, including cancellation.
        internal void Press(Path play){
            Stop();
            if(!Motion.Enabled || !IsVisible)return;
            if(Window.GetWindow(this)?.Content is Grid root && root.IsAncestorOf(this))
                flight=new Flight(this,root);
            approach=Contact;
            nextIcon=play;
            Playing=true;
            HoldFace=TemplatedParent is Button b && b.Name=="HeroAct";
            var duration=TimeSpan.FromMilliseconds(DurationMs);
            var step=new DoubleAnimation(0,1,duration);
            step.Completed+=(s,e)=>Stop();
            BeginAnimation(PhaseProperty,step);
            var reveal=new DoubleAnimationUsingKeyFrames();
            reveal.KeyFrames.Add(new DiscreteDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.Zero)));
            reveal.KeyFrames.Add(new DiscreteDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(DurationMs*Reveal))));
            reveal.KeyFrames.Add(new LinearDoubleKeyFrame(1,KeyTime.FromTimeSpan(duration)));
            play?.BeginAnimation(OpacityProperty,reveal);
        }
        void Approach(bool touch){
            double from=Contact;
            Contact=touch?1:0;
            BeginAnimation(ContactProperty,Motion.Enabled?Motion.Tween(from,touch?1:0,touch?185:220):null);
        }
        protected override void OnRender(DrawingContext c) {
            double size=Math.Min(ActualWidth,ActualHeight);
            if(size<=0)return;
            c.PushTransform(new TranslateTransform((ActualWidth-size)/2,(ActualHeight-size)/2));
            c.PushTransform(new ScaleTransform(size/100,size/100));
            bool dark=TemplatedParent is Button button && (button.Name=="HeroAct" || button.Name=="DetailAction" || button.Name=="Act" || button.Name=="PauseChosen" || button.Name=="PauseAll");
            double phase=Phase,fade=Motion.Ease((phase-FadeStart)/(.96-FadeStart));
            if(fade<1){
                c.PushOpacity(1-fade);
                Draw(c,Playing?approach:Contact,phase,dark);
                c.Pop();
            }
            if(phase>Reveal && nextIcon?.Visibility!=Visibility.Visible && (TemplatedParent as Button)?.Name!="HeroAct"){
                c.PushOpacity(Motion.Ease((phase-Reveal)/(1-Reveal)));
                Draw(c,Contact,-1,dark);
                c.Pop();
            }
            c.Pop();c.Pop();
        }
        internal static void Draw(DrawingContext c,double touch,double t,bool dark) {
            double Ease(double start,double length)=>Motion.Ease((t-start)/length);
            double contact=t<0?touch:touch+(1-touch)*Ease(0,.044);
            double stroke=Motion.Clamp((t-.034)/(Snap-.034));
            double load=stroke*stroke;
            var hinge=new RotateTransform(-14*load,pivot.X,pivot.Y);
            bool fault=t>=Snap,engaged=contact>.5;
            var metal=fault?(dark?warning:day):engaged?(dark?lit:green):(dark?night:day);
            c.PushTransform(new TranslateTransform(8,8));
            c.PushTransform(new ScaleTransform(.86,.89));
            c.DrawGeometry(metal,null,mount);
            c.PushTransform(hinge);
            c.DrawGeometry(metal,null,stub);
            if(t<Release)c.DrawRectangle(metal,null,new Rect(75,22,12,7));
            c.Pop();

            if(t<Release){
                c.PushTransform(hinge);
                DrawLever(c,metal,false);
                if(t>Snap-.032){
                    c.PushClip(new RectangleGeometry(new Rect(71,18,21*Ease(Snap-.032,.032),14)));
                    c.DrawGeometry(null,dark?darkBreak:breakLine,split);
                    c.Pop();
                }
                c.Pop();
            }
            if(t>=Snap && t<Snap+.112){
                double burst=Ease(Snap,.112);
                c.PushOpacity(1-Ease(Snap+.035,.077));
                c.PushTransform(new ScaleTransform(.7+.3*burst,.7+.3*burst,82,26));
                c.DrawGeometry(null,spark,impact);
                c.Pop();c.Pop();
            }
            // The heel is the local origin of the shoe. Only the toe moves through the stroke.
            var support=hinge.Transform(contactEdge)-heel;
            double loaded=Math.Atan2(support.Y,support.X)*180/Math.PI;
            const double rest=-54;
            double pitch=rest+(loaded-rest)*contact;
            // When the lever breaks the foot follows through briefly before lifting off.
            double follow=Ease(Release,.075);
            double back=Ease(Release+.075,.255);
            pitch+=12*follow;
            pitch+=(rest-pitch)*back;
            var ankle=heel+new RotateTransform(pitch).Value.Transform(new Vector(14,-17));
            c.PushTransform(new TranslateTransform(ankle.X,ankle.Y));
            c.PushTransform(new RotateTransform(-7+7*load*(1-back)));
            c.DrawGeometry(metal,null,leg);
            c.Pop();c.Pop();
            c.PushTransform(new TranslateTransform(heel.X,heel.Y));
            c.PushTransform(new RotateTransform(pitch));
            c.DrawGeometry(metal,null,shoe);
            c.Pop();c.Pop();
            c.Pop();c.Pop();
        }
    }

    // V800 side elevation in a 300 x 102 space, facing the direction of travel.
    // The body and the two identical wheel faces are shared by all visible rows.
    internal static class V800 {
        static readonly Brush black=Motion.Paint("#141317"),silver=Motion.Paint("#E5E5E8"),
            glint=Motion.Paint("#F5E1CB"),brake=Motion.Paint("#FA3D27"),running=Motion.Paint("#FFFAED");
        static readonly Geometry windows=Motion.Shape("M34 32 L41 14 Q43 7 54 7 H146 Q178 7 196 16 L234 35 Q237 38 231 38 L35 34Z");
        static readonly DrawingGroup body=Body(),wheel=Wheel();
        static LinearGradientBrush Finish(string top,string middle,string bottom,double at){
            var paint=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
            paint.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(top),0));
            paint.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(middle),at));
            paint.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(bottom),1));
            return paint;
        }
        static DrawingGroup Body(){
            var g=new DrawingGroup();
            using(var c=g.Open()){
                var roof=Finish("#FFF1DB","#C7AB91","#F2DECC",.56);
                var paint=Finish("#412C27","#BB8B70","#2C1A15",.29);
                var glass=Finish("#090C12","#1A1D24","#39363B",.70);
                var edge=Motion.Line(black,3);
                c.DrawGeometry(roof,Motion.Line(Motion.Paint("#846F61"),2.4),Motion.Shape("M4 40 L14 10 7 8 Q8 4 36 3 C77 1 133 1 163 3 Q188 4 208 14 L245 33 Q287 39 294 49 L297 53 3 51Z"));
                c.DrawGeometry(black,null,Motion.Shape("M4 39 L14 10 20 9 9 39Z M191 9 L197 6 204 7 204 11Z"));
                // Wraparound chrome, three panes and the small quarter window beside the mirror.
                c.DrawGeometry(glass,Motion.Line(silver,3.2),windows);
                c.DrawGeometry(silver,null,Motion.Shape("M34 34 L23 34 31 14 Q33 6 51 7 Q42 9 41 15Z"));
                c.DrawGeometry(null,Motion.Line(black,4),Motion.Shape("M91 9 L88 33 M153 9 L155 35 M205 22 L212 36"));
                c.DrawGeometry(Motion.Paint("#18F5EAE3"),null,Motion.Shape("M58 9 H78 L65 32 H45Z M170 10 L186 13 171 35 H154Z"));
                c.DrawRectangle(black,null,new Rect(30,51,245,30));
                c.DrawGeometry(paint,edge,Motion.Shape("M3 38 Q103 36 238 41 Q275 41 295 49 Q299 53 298 81 L296 88 272 89 C275 43 218 43 221 89 H85 C88 42 30 42 33 89 L3 85 Q0 83 3 71Z"));
                c.DrawGeometry(Finish("#59382B","#32201A","#241614",.45),null,Motion.Shape("M86 84 Q84 61 65 57 Q91 46 150 48 Q203 49 231 61 Q220 68 220 84Z"));
                c.DrawGeometry(Finish("#926C58","#63463B","#38221D",.55),null,Motion.Shape("M108 76 C116 68 192 68 207 76 Q208 79 186 79 L117 78Z"));
                c.DrawGeometry(null,Motion.Line(glint,2.5),Motion.Shape("M9 37 L236 40 M88 80 L219 82 M5 74 L32 76 M276 82 H295"));
                c.DrawGeometry(null,Motion.Line(black,1.7),Motion.Shape("M86 39 Q85 50 92 71 L95 86 M157 40 L159 87 M212 39 L216 86"));
                var handles=Motion.Shape("M139 45 H154 M161 45 H175 M227 47 H236");
                c.DrawGeometry(null,Motion.Line(black,4.8),handles);
                c.DrawGeometry(null,Motion.Line(silver,2.9),handles);
                c.DrawGeometry(silver,edge,Motion.Shape("M202 36 L203 30 Q203 26 210 27 L215 32 212 35Z"));
                c.DrawGeometry(black,null,Motion.Shape("M282 51 L297 50 298 78 286 77Z"));
                c.DrawGeometry(null,Motion.Line(silver,2.5),Motion.Shape("M286 54 V70 M280 78 H296"));
            }
            g.Freeze();return g;
        }
        static DrawingGroup Wheel(){
            var g=new DrawingGroup();
            using(var c=g.Open()){
                c.DrawEllipse(black,null,new Point(),21,21);
                c.DrawEllipse(Finish("#EDE9E4","#9F9FA1","#F6F6F6",.48),null,new Point(),14.5,14.5);
                var ring=Motion.Line(Motion.Paint("#343335"),2.7);
                for(int i=0;i<12;i++){
                    c.PushTransform(new RotateTransform(i*30));
                    c.DrawLine(ring,new Point(-1.2,-11.3),new Point(1.2,-11.3));
                    c.Pop();
                }
                c.DrawEllipse(black,Motion.Line(silver,1),new Point(),3.6,3.6);
            }
            g.Freeze();return g;
        }
        // The vehicle position always comes from the measured fraction. Only the scenery loops.
        static LinearGradientBrush Fade(string a,string b){
            var brush=new LinearGradientBrush((Color)ColorConverter.ConvertFromString(a),
                (Color)ColorConverter.ConvertFromString(b),0);
            brush.Freeze();return brush;
        }
        static readonly Brush wind=Fade("#00FFF2DB","#D5FFECD3"),tail=Fade("#00FF4B29","#ECFF5637"),
            lamp=Fade("#99FFEBD5","#00FFEBD5"),asphalt=Fade("#00D5E1EB","#A8E4EDF0");
        static readonly Pen rimLight=Motion.Line(glint,3.5);
        static readonly Geometry reflection=Motion.Shape("M0 40 L25 0 H57 L32 40Z M40 40 L65 0 H70 L45 40Z");
        static readonly Brush gleam=Motion.Paint("#4AFDF4E2");
        static void Rush(DrawingContext c,double phase,double intensity){
            double cycle=phase*2*Math.PI;
            double reach=.32+1.32*intensity;
            double trail=reach*(266+36*Math.Sin(3*cycle)+13*Math.Cos(7*cycle));
            c.PushOpacity(.4+.6*intensity);
            c.DrawRectangle(tail,null,new Rect(6-trail,42,trail,5));
            c.DrawRectangle(lamp,null,new Rect(293,48,68+100*intensity+16*Math.Sin(cycle*4),4));
            c.Pop();
            // Stagger the streaks and fade at each wrap so the loop has no visible seam.
            void Streak(double t,double start,double y,double travel,double length,double thickness,Brush brush){
                t-=Math.Floor(t);
                double envelope=Math.Sin(Math.PI*t);
                length*=.54+.94*intensity;
                c.PushOpacity((.34+.66*intensity)*envelope*envelope);
                c.DrawRoundedRectangle(brush,null,new Rect(start-travel*t-length,y,length,thickness),2,2);
                c.Pop();
            }
            Streak(phase*4,24,12,224,135,3,wind);
            Streak(phase*5+.37,16,27,238,88,3.5,wind);
            Streak(phase*3+.78,35,64,306,165,3,wind);
            Streak(phase*6+.5,30,79,186,105,3,wind);
            // On takeoff there is no room behind the car, so show the approaching air too.
            Streak(phase*3+.12,714,14,496,146,3,asphalt);
            Streak(phase*4+.68,663,68,464,85,3,asphalt);
            Streak(phase*3+.1,585,85,812,90,3,asphalt);
            Streak(phase*3+.6,575,95,812,133,4,asphalt);
        }
        const int turns=9;
        static readonly Brush marker=Fade("#22F1F5FC","#C9F1F5FC");
        static readonly Brush flash=RoadLight();
        static Brush RoadLight(){
            var light=new LinearGradientBrush(Colors.Transparent,Colors.Transparent,0);
            light.GradientStops.Add(new GradientStop(Color.FromArgb(136,255,255,255),.58));
            light.Freeze();return light;
        }
        static void Road(DrawingContext c,double span,double road,double scale,double phase){
            // Three marker intervals per loop, matching the distance the wheels roll.
            double step=2*Math.PI*21*scale*turns/3;
            double offset=step*((phase*3)%1);
            for(double x=-offset;x<span+step*.18;x+=step){
                c.DrawRoundedRectangle(marker,null,new Rect(x,road-4,step*.28,1.45),.7,.7);
                c.DrawRectangle(flash,null,new Rect(x-step*.18,road,step*.46,2));
            }
            // A slower, more distant row of reflections gives depth even at 0%.
            for(double x=-2*step*phase;x<span;x+=2*step)
                c.DrawRectangle(asphalt,null,new Rect(x,road-9,step*.44,1));
        }
        internal static void Draw(DrawingContext c,double x,double road,double width,bool stopped,double phase,double span,double intensity){
            bool racing=phase>=0;
            double scale=width/300,angle=x/(21*scale)*180/Math.PI+(racing?phase*turns*360:0);
            if(racing){
                c.PushOpacity(.62+.38*intensity);
                Road(c,span,road,scale,phase);
                c.Pop();
            }
            c.PushTransform(new TranslateTransform(x,road-102*scale));
            c.PushTransform(new ScaleTransform(scale,scale));
            if(racing){
                Rush(c,phase,intensity);
                // The body rides lightly on the suspension. Tyres stay on the baseline.
                c.PushTransform(new TranslateTransform(0,1.2*Math.Sin(phase*8*Math.PI)+.45*Math.Sin(phase*14*Math.PI)));
            }
            c.DrawDrawing(body);
            c.DrawRoundedRectangle(brake,null,new Rect(2,39,stopped?10:6,stopped?23:14),2,2);
            c.DrawRoundedRectangle(stopped?silver:running,null,new Rect(279,47,17,5),2,2);
            if(racing){
                c.PushClip(windows);
                c.PushTransform(new TranslateTransform(298-406*((phase*2)%1),0));
                c.DrawGeometry(gleam,null,reflection);
                c.Pop();c.Pop();c.Pop();
            }
            void Axle(double at){
                c.PushTransform(new TranslateTransform(at,81));
                c.PushTransform(new RotateTransform(angle));
                c.DrawDrawing(wheel);
                if(racing)c.DrawLine(rimLight,new Point(-11,0),new Point(-5,7));
                c.Pop();c.Pop();
            }
            Axle(59);Axle(246.3);
            c.Pop();c.Pop();
        }
    }

    // One native, virtualized row. Interpolate the pixel offset instead of
    // recycling the entire set of thumbnails each time the wheel turns.
    // A card slides out of the button through a cosine-shaped opening.
    // Work in physical pixels. Every scanline maps directly to the original
    // card, so diagonal edges need neither triangle seams nor a full-window 3D pass.
    sealed class LinkArrival : FrameworkElement {
        const int DurationMs=500;
        static readonly DependencyProperty PhaseProperty=DependencyProperty.Register("Phase",typeof(double),typeof(LinkArrival),
            new PropertyMetadata(0d,(d,e)=>((LinkArrival)d).Bend((double)e.NewValue)));
        readonly FrameworkElement target;
        readonly Grid root;
        readonly List<FrameworkElement> shifted=new List<FrameworkElement>();
        // Normalized slot, window height and lip depth from the reference
        // silhouette. The button remains full size for input.
        const double SlotRatio=.044, WindowRatio=.51, LipRatio=.056;
        readonly bool horizontal,reverse,card;
        readonly double dpi,mouth,distance,reach,slideFraction,extension;
        readonly Rect from,to;
        readonly int[] texture,pixels;
        readonly ulong[] row;
        readonly int texWidth,texHeight;
        readonly WriteableBitmap frame;
        readonly int left;
        int top;
        double step;
        public event Action Finished;

        public LinkArrival(Grid root,Rect start,FrameworkElement target,bool card) {
            this.root=root;this.target=target;this.card=card;
            IsHitTestVisible=false;
            dpi=VisualTreeHelper.GetDpi(root).DpiScaleX;
            var crop=card ? new Rect(8,3,target.ActualWidth-16,target.ActualHeight-67)
                          : new Rect(0,0,target.ActualWidth,target.ActualHeight);
            var dest=new Rect(target.TranslatePoint(crop.Location,root),crop.Size);
            horizontal=!card && Math.Abs(dest.X-start.X)>Math.Abs(dest.Y-start.Y)*1.6;
            to=DeviceRect(dest);
            var source=DeviceRect(start);
            if(card){
                double widthAtButton=Math.Min(source.Width,to.Width*SlotRatio);
                source.X+=(source.Width-widthAtButton)/2;
                source.Width=widthAtButton;
            }
            from=source;
            reverse=to.Top<from.Top;
            mouth=reverse?Math.Max(from.Top,to.Bottom):Math.Min(from.Bottom,to.Top);
            distance=reverse?mouth-to.Top:to.Bottom-mouth;
            // Timing reference: https://www.raphaelsalaja.com/work/genie
            // On the strip, keep the neck closed until halfway through the
            // restore. The full-size list and title keep their own geometry.
            if(card){
                reach=.5;
                slideFraction=1;
                extension=Math.Max(0,distance*WindowRatio/(1+LipRatio)-to.Height);
            }else{
                double gap=Math.Max(0,distance-to.Height);
                double across=(Math.Abs(from.Left-to.Left)+Math.Abs(from.Right-to.Right))/8;
                double slide=Math.Max(1,Math.Floor(Math.Log(1+distance/(2*dpi))));
                double bend=Math.Floor(Math.Log(1+across/(2*dpi)));
                double meet=slide*Math.Acos(1-2*gap/distance)/Math.PI;
                double total=slide+Math.Max(0,bend-meet);
                reach=Math.Max(.01,Math.Max(bend,meet)/total);
                slideFraction=slide/total;
            }

            // One high-density snapshot for the whole animation. Bound the
            // allocation for very large displays and wide list rows.
            double scale=Math.Min(3,Math.Sqrt(4000000/(to.Width*to.Height)));
            texWidth=(int)Math.Ceiling(to.Width*scale);
            texHeight=(int)Math.Ceiling(to.Height*scale);
            texture=new int[texWidth*texHeight];
            Snapshot(crop);
            left=(int)Math.Floor(Math.Min(from.Left,to.Left));
            int width=(int)Math.Ceiling(Math.Max(from.Right,to.Right))-left;
            int height=(int)Math.Ceiling(to.Height+extension)+1;
            frame=new WriteableBitmap(width,height,96*dpi,96*dpi,PixelFormats.Pbgra32,null);
            row=new ulong[width];
            pixels=new int[width*height];
            RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.Linear);
            Grid.SetRowSpan(this,Math.Max(1,root.RowDefinitions.Count));
            Panel.SetZIndex(this,5);
            root.Children.Add(this);
            target.Unloaded+=Stop;
            target.DataContextChanged+=Recycled;
            root.SizeChanged+=Stop;
            target.Opacity=0;
            var phase=new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(DurationMs));
            phase.Completed+=Stop;
            BeginAnimation(PhaseProperty,phase);
        }
        static readonly Matrix Swap=new Matrix(0,1,1,0,0,0);
        Rect DeviceRect(Rect r){
            if(horizontal)r=Rect.Transform(r,Swap);
            r.Scale(dpi,dpi);
            return r;
        }
        void Snapshot(Rect crop){
            var face=new DrawingVisual();
            using(var dc=face.RenderOpen()){
                if(horizontal)dc.PushTransform(new MatrixTransform(Swap));
                dc.DrawRectangle(new VisualBrush(target){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=crop},null,new Rect(crop.Size));
                if(card){
                    var tint=new LinearGradientBrush(Color.FromArgb(75,198,246,115),Color.FromArgb(0,198,246,115),90);
                    dc.DrawRoundedRectangle(tint,null,new Rect(crop.Size),13,13);
                }
                if(horizontal)dc.Pop();
            }
            var image=new RenderTargetBitmap(texWidth,texHeight,96*dpi*texWidth/to.Width,96*dpi*texHeight/to.Height,PixelFormats.Pbgra32);
            image.Render(face);
            image.CopyPixels(texture,texWidth*4,0);
        }

        static double Curve(double t)=>.5-.5*Math.Cos(Math.PI*Motion.Clamp(t));
        // Keep four premultiplied channels in separate 16-bit lanes.
        static ulong Channels(uint c)=>(c&0x00ff00ffU)|((ulong)(c&0xff00ff00U)<<24);
        const ulong Lanes=0x00ff00ff00ff00ffUL;
        void Bend(double t){
            if(Parent==null)return;
            double slide=Curve(t/slideFraction);
            double bend=Curve((1-t)/reach);
            double length=to.Height+extension*bend;
            double lip=card?LipRatio*Curve(t/.20):0;
            double travel=distance*(slide+lip)/(1+lip);
            double y0=reverse?mouth-travel:mouth+travel-length;
            top=(int)Math.Floor(y0);
            int width=frame.PixelWidth;
            // Skip the part of the buffer still inside the slot.
            int first=Math.Max(0,(int)Math.Floor((reverse?y0:Math.Max(y0,mouth))-top));
            int last=Math.Min(frame.PixelHeight,(int)Math.Ceiling((reverse?Math.Min(mouth,y0+length):y0+length)-top));
            Array.Clear(pixels,0,first*width);
            Array.Clear(pixels,last*width,pixels.Length-last*width);
            for(int y=first;y<last;y++){
                Array.Clear(row,0,width);
                // Eight interleaved subpixel samples resolve both the curved
                // silhouette and small details in the compressed part of the card.
                for(int j=0;j<8;j++){
                    double screenY=top+y+(j+.5)/8;
                    double v=(screenY-y0)/length;
                    double along=(reverse?mouth-screenY:screenY-mouth)/distance;
                    if(v<0 || v>=1 || along<0)continue;
                    double path=card?slide-WindowRatio*(reverse?v:1-v):along;
                    double k=bend*(1-Curve(path));
                    double x0=to.X+(from.X-to.X)*k-left;
                    double span=to.Width+(from.Width-to.Width)*k;
                    double delta=texWidth/span, dx=((3*j%8)+.5)/8;
                    int start=Math.Max(0,(int)Math.Ceiling(x0-dx));
                    int end=Math.Min(width,(int)Math.Ceiling(x0+span-dx));
                    int index=(int)(v*texHeight)*texWidth;
                    double sample=(start+dx-x0)*delta;
                    if(delta<=8){
                        for(int x=start;x<end;x++,sample+=delta)
                            row[x]+=Channels((uint)texture[index+Math.Min(texWidth-1,(int)sample)]);
                    }else{
                        // Integrate the narrow footprint between samples. Tiny
                        // strokes otherwise shimmer as the neck crosses a pixel.
                        int shift=delta>32?3:delta>16?2:1;
                        int count=1<<shift;
                        double stride=delta/(8*count);
                        sample-=stride*(count-1)*.5;
                        for(int x=start;x<end;x++,sample+=delta){
                            ulong sum=0;
                            for(int i=0;i<count;i++){
                                int col=Math.Max(0,Math.Min(texWidth-1,(int)(sample+i*stride)));
                                sum+=Channels((uint)texture[index+col]);
                            }
                            row[x]+=(sum>>shift)&Lanes;
                        }
                    }
                }
                for(int x=0;x<width;x++){
                    ulong avg=((row[x]+0x0004000400040004UL)>>3)&Lanes;
                    pixels[y*width+x]=(int)(avg|(avg>>24));
                }
            }
            frame.WritePixels(new Int32Rect(0,0,width,frame.PixelHeight),pixels,width*4,0);
            InvalidateVisual();
            double move=step*(Curve((t-.27)/.48)-1);
            foreach(var slot in shifted)
                if(slot.RenderTransform is TranslateTransform offset && !offset.IsFrozen)offset.X=move;
            target.Opacity=Motion.Ease((t-.90)/.09);
            Opacity=1-Motion.Ease((t-.94)/.06);
        }
        protected override void OnRender(DrawingContext dc){
            if(horizontal)dc.PushTransform(new MatrixTransform(Swap));
            dc.DrawImage(frame,new Rect(left/dpi,top/dpi,frame.PixelWidth/dpi,frame.PixelHeight/dpi));
            if(horizontal)dc.Pop();
        }
        public void MakeRoom(CardStrip deck) {
            step=deck.Step;
            for(int i=1;i<deck.Items.Count && i*deck.Step<deck.ActualWidth+deck.Step;i++){
                var slot=deck.ItemContainerGenerator.ContainerFromIndex(i) as ListBoxItem;
                if(slot==null)continue;
                slot.RenderTransform=new TranslateTransform(-step,0);
                shifted.Add(slot);
            }
        }
        void Recycled(object sender,DependencyPropertyChangedEventArgs e)=>Stop();
        public void Stop(object sender=null,EventArgs args=null){
            if(Parent==null)return;
            root.SizeChanged-=Stop;
            target.Unloaded-=Stop;
            target.DataContextChanged-=Recycled;
            target.ClearValue(OpacityProperty);
            foreach(var slot in shifted)slot.ClearValue(RenderTransformProperty);
            root.Children.Remove(this);
            Finished?.Invoke();
        }
    }

    public sealed class CardStrip : ListBox {
        public static readonly Geometry LinkMark=Motion.Shape("M10,13 A5,5 0 0 0 17,13 L21,9 A5,5 0 0 0 14,2 L12,4 M14,11 A5,5 0 0 0 7,11 L3,15 A5,5 0 0 0 10,22 L12,20");
        static readonly DependencyProperty SlideProperty=DependencyProperty.Register("Slide",typeof(double),typeof(CardStrip),
            new PropertyMetadata(0d,(d,e)=>((CardStrip)d).viewport?.ScrollToHorizontalOffset((double)e.NewValue)));
        ScrollViewer viewport;
        public double Step {get;set;}
        double destination;
        bool sliding;
        public override void OnApplyTemplate(){
            base.OnApplyTemplate();
            viewport=GetTemplateChild("PART_ScrollViewer") as ScrollViewer;
        }
        public void Move(double steps){
            if(viewport==null || viewport.ScrollableWidth<=0)return;
            double from=viewport.HorizontalOffset;
            double origin=sliding?destination:from;
            double next=origin+steps*Step;
            if(steps==-1 && origin>=viewport.ScrollableWidth-.5)
                next=Math.Floor((origin-.5)/Step)*Step;
            destination=Math.Max(0,Math.Min(viewport.ScrollableWidth,next));
            if(!Motion.Enabled){
                viewport.ScrollToHorizontalOffset(destination);
                return;
            }
            sliding=true;
            var change=Motion.Tween(from,destination,235);
            change.FillBehavior=FillBehavior.HoldEnd;
            change.Completed+=(s,e)=>sliding=false;
            BeginAnimation(SlideProperty,change);
        }
        public void JumpToStart(){
            sliding=false;
            BeginAnimation(SlideProperty,null);
            viewport?.ScrollToLeftEnd();
        }
        protected override void OnPreviewMouseWheel(System.Windows.Input.MouseWheelEventArgs e){
            Move(-e.Delta/120.0);
            e.Handled=true;
        }
    }

    // Read larger images only for visible cards. Recycled slots may acquire a
    // different task while decoding, so a late result must never replace it.
    public sealed class Artwork : Border {
        public static readonly DependencyProperty SourceProperty=DependencyProperty.Register("Source",typeof(ImageSource),typeof(Artwork),
            new PropertyMetadata(null,(o,e)=>((Artwork)o).Display()));
        public ImageSource Source {get=>(ImageSource)GetValue(SourceProperty);set=>SetValue(SourceProperty,value);}
        static readonly System.Threading.SemaphoreSlim slots=new System.Threading.SemaphoreSlim(2);
        int version;
        public Artwork(){
            DataContextChanged+=(o,e)=>{InvalidateVisual();};
            Loaded+=(o,e)=>Display();
            Unloaded+=(o,e)=>{version++;Background=null;};
        }
        static ImageBrush BrushFor(ImageSource image){
            return new ImageBrush(image){Stretch=Stretch.UniformToFill,
                AlignmentY=image.Width>image.Height ? AlignmentY.Top : AlignmentY.Center};
        }
        // Draw the source identity immediately, including the frame captured by LinkArrival.
        static readonly Brush tint=Motion.Paint("#1EC8F379"),edge=Motion.Paint("#26FFFFFF");
        protected override void OnRender(DrawingContext dc){
            if((Background==null || Background.Opacity<1) && DataContext is Row row &&
                ActualWidth>24 && ActualHeight>24 && Uri.TryCreate(row.Url,UriKind.Absolute,out var site)){
                bool hero=Name=="HeroPoster";
                string host=site.IdnHost;
                if(host.StartsWith("www."))host=host.Substring(4);
                double w=ActualWidth,h=ActualHeight,x=w*(hero?.73:.5),y=h*(hero?.46:.49);
                double r=Math.Min(w*.33,h*.55);
                var bounds=new Rect(RenderSize);
                var clip=new RectangleGeometry(bounds,CornerRadius.TopLeft,CornerRadius.TopLeft);
                dc.PushClip(clip);
                dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(28,31,36),Color.FromRgb(47,55,58),-26),null,bounds);
                var line=new Pen(edge,1);
                for(int i=0;i<4;i++){
                    double radius=r*(1.12+i*.16);
                    dc.DrawEllipse(i==0?tint:null,line,new Point(x+r*.83,y-r*.35),radius,radius);
                }
                var name=SurfaceMotion.Text(this,host,hero?24:15,Brushes.White,w*(hero?.44:.72),true);
                dc.PushTransform(new TranslateTransform(x-11,y-22));
                dc.DrawGeometry(null,Motion.Line(Brushes.White,1.8),CardStrip.LinkMark);
                dc.Pop();
                dc.DrawText(name,new Point(x-name.Width*.5,y+9));
                dc.Pop();
            }
            base.OnRender(dc);
        }
        void Reveal(ImageSource source){
            var brush=BrushFor(source);
            if(Motion.Enabled && Background==null)
                brush.BeginAnimation(Brush.OpacityProperty,Motion.Tween(0,1,210));
            Background=brush;
        }
        async void Display(){
            int id=++version;
            Background=null;
            if(!IsLoaded || Source==null || !(DataContext is Row row))return;
            var source=Source;
            if(source.Width>=900){Reveal(source);return;}
            await slots.WaitAsync();
            try{
                if(id!=version)return;
                var image=await System.Threading.Tasks.Task.Run(()=>Covers.Preview(row.Url));
                if(id==version && row==DataContext)
                    Reveal(image!=null && image.PixelWidth>source.Width ? image : source);
            }finally{slots.Release();}
        }
    }

    public sealed class ProgressStrip : FrameworkElement {
        public static readonly DependencyProperty StateProperty=DependencyProperty.Register("State",typeof(string),typeof(ProgressStrip),
            new FrameworkPropertyMetadata("",FrameworkPropertyMetadataOptions.AffectsRender,(o,e)=>((ProgressStrip)o).BeginAnimation(PositionProperty,null)));
        public string State{get=>(string)GetValue(StateProperty);set=>SetValue(StateProperty,value);}
        public static readonly DependencyProperty FractionProperty=DependencyProperty.Register("Fraction",typeof(double),typeof(ProgressStrip),
            new PropertyMetadata(0d,(o,e)=>((ProgressStrip)o).Change((double)e.NewValue)));
        public static readonly DependencyProperty PositionProperty=DependencyProperty.Register("Position",typeof(double),typeof(ProgressStrip),
            new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty InkProperty=DependencyProperty.Register("Ink",typeof(Brush),typeof(ProgressStrip),
            new FrameworkPropertyMetadata(Brushes.SeaGreen,FrameworkPropertyMetadataOptions.AffectsRender));
        public double Fraction{get=>(double)GetValue(FractionProperty);set=>SetValue(FractionProperty,value);}
        public double Position{get=>(double)GetValue(PositionProperty);set=>SetValue(PositionProperty,value);}
        public Brush Ink{get=>(Brush)GetValue(InkProperty);set=>SetValue(InkProperty,value);}
        public static readonly DependencyProperty DrivingProperty=DependencyProperty.Register("Driving",typeof(bool),typeof(ProgressStrip),
            new PropertyMetadata(false,(o,e)=>((ProgressStrip)o).UpdateDrive()));
        public bool Driving{get=>(bool)GetValue(DrivingProperty);set=>SetValue(DrivingProperty,value);}
        public static readonly DependencyProperty BytesPerSecondProperty=DependencyProperty.Register("BytesPerSecond",typeof(double),typeof(ProgressStrip));
        public double BytesPerSecond{get=>(double)GetValue(BytesPerSecondProperty);set=>SetValue(BytesPerSecondProperty,value);}
        static readonly DependencyProperty PhaseProperty=DependencyProperty.Register("Phase",typeof(double),typeof(ProgressStrip),
            new FrameworkPropertyMetadata(-1d,FrameworkPropertyMetadataOptions.AffectsRender,
                (o,e)=>((ProgressStrip)o).Advance((double)e.OldValue,(double)e.NewValue)));
        double travel,intensity;
        void Advance(double previous,double now){
            if(previous<0 || now<0){travel=intensity=0;return;}
            // Integrate the rate instead of restarting the clock on each speed sample.
            double step=now-previous;
            if(step<0)step+=1;
            double mib=BytesPerSecond/1048576;
            double target=mib>0 ? 1-14/(14+mib) : 0;
            double old=intensity;
            intensity+=(target-old)*(1-Math.Exp(-6*step));
            // A small idle speed keeps the road moving even before the first byte.
            travel=(travel+step*(.38+1.55*(old+intensity)/2))%1;
        }
        void UpdateDrive(){
            var run=Driving && IsVisible && Motion.Enabled;
            BeginAnimation(PhaseProperty,run?new DoubleAnimation(0,1,TimeSpan.FromSeconds(1.35)){
                RepeatBehavior=RepeatBehavior.Forever}:null);
        }
        public ProgressStrip(){
            IsVisibleChanged+=(s,e)=>{if(Driving)UpdateDrive();};
            DataContextChanged+=(o,e)=>{
                BeginAnimation(PositionProperty,null);
                intensity=0;
                Position=e.NewValue is Row row?row.Fraction:Fraction;
            };
        }
        void Change(double v){
            double old=Position;Position=v;
            bool interpolate=State=="下载中" && IsVisible && Motion.Enabled && v>old && v-old<.5;
            BeginAnimation(PositionProperty,interpolate?Motion.Tween(old,v,460):null);
        }
        static readonly Brush rest=Motion.Paint("#52FFFFFF");
        protected override void OnRender(DrawingContext c){
            double w=ActualWidth,h=Math.Min(3,ActualHeight);if(h<1 || w<5)return;
            bool showCar=w>=62 && (State=="排队中" || State=="下载中" || State=="已暂停" || State=="暂停中");
            double y=showCar?ActualHeight-h:(ActualHeight-h)/2;
            double progress=Motion.Clamp(Position);
            c.DrawRoundedRectangle(rest,null,new Rect(0,y,w,h),h/2,h/2);
            if(progress>0)c.DrawRoundedRectangle(Ink,null,new Rect(0,y,w*progress,h),h/2,h/2);
            if(showCar){
                double size=Math.Min(Math.Min(Name=="HeroRoad"?76:60,w*.52),(y-.5)*300/102);
                double phase=State=="下载中" && (double)GetValue(PhaseProperty)>=0?travel:-1;
                if(size>0)V800.Draw(c,(w-size)*progress,y,size,State!="下载中",phase,w,intensity);
            }
        }
    }

    // Both surfaces can reverse while moving. Start from the current animated
    // value and keep the destination as the base value after the clock stops.
    internal static class SurfaceMotion {
        sealed class Spring : EasingFunctionBase {
            public bool Gentle;
            protected override Freezable CreateInstanceCore()=>new Spring{Gentle=Gentle};
            protected override double EaseInCore(double t){
                // WPF can retarget on the first tick. Cancel t before division so t=0 stays finite.
                double frequency=Gentle?5.1:9.1,b=frequency*t;
                return t>=1?1:1-Math.Exp(-7.8*t)*(Math.Cos(b)+7.8/frequency*Math.Sin(b));
            }
        }
        public static void To(FrameworkElement view,DependencyProperty key,double end,double ms,Action finish=null){
            double start=(double)view.GetValue(key);
            view.BeginAnimation(key,null);
            view.SetValue(key,end);
            if(!Motion.Enabled || double.IsNaN(start) || double.IsInfinity(start) || Math.Abs(end-start)<.001){finish?.Invoke();return;}
            var a=new DoubleAnimation(start,end,TimeSpan.FromMilliseconds(ms)){
                EasingFunction=new Spring{Gentle=view is PhotoStage,EasingMode=EasingMode.EaseIn},FillBehavior=FillBehavior.Stop
            };
            if(finish!=null)a.Completed+=(s,e)=>finish();
            view.BeginAnimation(key,a);
        }
        public static FormattedText Text(Visual view,string text,double size,Brush ink,double width,bool bold=false){
            return new FormattedText(text,System.Globalization.CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI, Microsoft YaHei UI"),FontStyles.Normal,
                    bold?FontWeights.SemiBold:FontWeights.Normal,FontStretches.Normal),
                size,ink,VisualTreeHelper.GetDpi(view).PixelsPerDip){
                MaxTextWidth=width,MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis
            };
        }
    }

    // Render the original bitmap directly. As the frame grows, interpolate
    // its crop from the thumbnail's fill to the full, uncut photograph.
    public sealed class PhotoStage : FrameworkElement {
        static readonly DependencyProperty Progress=DependencyProperty.Register("Progress",typeof(double),typeof(PhotoStage),
            new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
        static readonly DependencyProperty Offset=DependencyProperty.Register("Offset",typeof(double),typeof(PhotoStage),
            new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
        static readonly Geometry cross=Motion.Shape("M-5,-5 L5,5 M-5,5 L5,-5");
        static readonly Brush closeFill=Motion.Paint("#D52C2C2F");
        static readonly Pen closeStroke=Motion.Line(Brushes.White,2);
        FrameworkElement anchor;
        IInputElement focus;
        Row item;
        BitmapSource photo;
        FormattedText caption;
        Rect source;
        Point grab;
        Vector drag;
        Vector originDrag;
        long downAt;
        bool closing,orphan;
        int version;
        public PhotoStage(){
            LostMouseCapture+=(s,e)=>{if(!closing && item!=null && dragging)Release(false);};
            Unloaded+=(s,e)=>Reset();
        }
        bool dragging,moved;
        bool Anchored()=>anchor!=null && anchor.IsLoaded && anchor.IsVisible && anchor.DataContext==item && anchor.ActualWidth>0;
        void MeasureSource(){
            if(!Anchored())return;
            source=new Rect(anchor.TranslatePoint(new Point(),this),anchor.RenderSize);
        }
        void SetPhoto(BitmapSource image){
            photo=image;
            var size=image.PixelWidth+" × "+image.PixelHeight;
            string name=item.Data.Title;
            caption=SurfaceMotion.Text(this,string.IsNullOrWhiteSpace(name)?size:name+"    ·    "+size,
                14,Brushes.White,Math.Max(80,ActualWidth-110));
            InvalidateVisual();
        }
        internal async void Open(FrameworkElement origin,Row row,BitmapSource image){
            if(item!=null || image==null)return;
            int current=++version;
            focus=System.Windows.Input.Keyboard.FocusedElement;
            anchor=origin;item=row;closing=false;orphan=false;
            if(origin.ToolTip is ToolTip tip)tip.IsOpen=false;
            Visibility=Visibility.Visible;
            UpdateLayout();
            MeasureSource();
            SetPhoto(image);
            Focus();
            SurfaceMotion.To(this,Progress,1,455);
            if(image.PixelWidth>=ActualWidth*VisualTreeHelper.GetDpi(this).DpiScaleX)return;
            var full=await System.Threading.Tasks.Task.Run(()=>Covers.Preview(row.Url));
            if(version==current && !closing && full!=null && full.PixelWidth>photo.PixelWidth)SetPhoto(full);
        }
        internal void ClosePhoto(){
            if(closing || item==null)return;
            dragging=false;closing=true;
            if(IsMouseCaptured)ReleaseMouseCapture();
            orphan=!Anchored();
            if(!orphan)MeasureSource();
            ReturnOffset();
            SurfaceMotion.To(this,Progress,0,orphan?180:360,Reset);
        }
        void Reset(){
            ++version;
            dragging=false;moved=false;drag=new Vector();
            if(IsMouseCaptured)ReleaseMouseCapture();
            bool restore=IsKeyboardFocusWithin;
            Visibility=Visibility.Collapsed;
            photo=null;caption=null;item=null;anchor=null;
            BeginAnimation(Offset,null);SetValue(Offset,0d);
            BeginAnimation(Progress,null);SetValue(Progress,0d);
            if(focus is UIElement element && element.IsVisible && element.IsEnabled && restore)element.Focus();
            focus=null;
        }
        protected override void OnRenderSizeChanged(SizeChangedInfo info){
            base.OnRenderSizeChanged(info);
            if(photo!=null){MeasureSource();SetPhoto(photo);}
        }
        protected override void OnMouseLeftButtonDown(System.Windows.Input.MouseButtonEventArgs e){
            e.Handled=true;
            if(closing || item==null)return;
            grab=e.GetPosition(this);
            downAt=System.Diagnostics.Stopwatch.GetTimestamp();
            moved=false;
            dragging=CaptureMouse();
        }
        protected override void OnMouseMove(System.Windows.Input.MouseEventArgs e){
            if(!dragging)return;
            var delta=e.GetPosition(this)-grab;
            Pull(delta);
        }
        void Pull(Vector delta){
            if(!moved){
                if(delta.Length<4)return;
                moved=true;
                originDrag=drag*(double)GetValue(Offset);
                double grabbed=(double)GetValue(Progress);
                BeginAnimation(Progress,null);SetValue(Progress,grabbed);
                BeginAnimation(Offset,null);SetValue(Offset,1d);
            }
            drag=originDrag+delta;
            InvalidateVisual();
        }
        protected override void OnMouseLeftButtonUp(System.Windows.Input.MouseButtonEventArgs e){
            e.Handled=true;
            if(!dragging)return;
            double dy=Math.Abs((e.GetPosition(this)-grab).Y);
            double ms=1000.0*(System.Diagnostics.Stopwatch.GetTimestamp()-downAt)/System.Diagnostics.Stopwatch.Frequency;
            Release((e.GetPosition(this)-grab).Length<5 || dy>ActualHeight*.13 || (dy>20 && dy>ms*.65));
        }
        void ReturnOffset(){
            SurfaceMotion.To(this,Offset,0,315);
        }
        void Release(bool dismiss){
            dragging=false;
            if(IsMouseCaptured)ReleaseMouseCapture();
            if(dismiss){ClosePhoto();return;}
            ReturnOffset();
            SurfaceMotion.To(this,Progress,1,360);
        }
        static double Mix(double a,double b,double t)=>a+(b-a)*t;
        protected override void OnRender(DrawingContext dc){
            if(photo==null)return;
            var p=(double)GetValue(Progress);
            double amount=Motion.Clamp(p),offset=(double)GetValue(Offset);
            var d=drag*offset;
            double pull=Motion.Clamp(Math.Abs(d.Y)/Math.Max(1,ActualHeight*.46));
            var window=new Rect(RenderSize);
            dc.DrawRectangle(Brushes.Transparent,null,window);
            dc.PushOpacity(.987*amount*(1-.69*pull));
            dc.DrawRectangle(Brushes.Black,null,window);
            dc.Pop();
            double iw=photo.PixelWidth,ih=photo.PixelHeight;
            double scale=Math.Min((ActualWidth-68)/iw,(ActualHeight-132)/ih);
            double native=1/VisualTreeHelper.GetDpi(this).DpiScaleX;
            scale=Math.Min(scale,Math.Max(native,Math.Min(2*native,600/iw)));
            double t=orphan?1:p;
            var center=new Point(Mix(source.X+source.Width*.5,ActualWidth*.5,t)+d.X,
                Mix(source.Y+source.Height*.5,ActualHeight*.5-6,t)+d.Y);
            double w=Mix(source.Width,iw*scale,t)*(1-.32*pull);
            double h=Mix(source.Height,ih*scale,t)*(1-.32*pull);
            if(w<1 || h<1)return;
            var frame=new Rect(center.X-w/2,center.Y-h/2,w,h);
            double fill=Math.Max(w/iw,h/ih);
            double align=anchor is Artwork && iw>ih ? amount*.5 : .5;
            double radius=Mix(anchor.Name=="Poster"?7:13,10,amount);
            dc.PushOpacity(orphan?amount:1);
            dc.PushClip(new RectangleGeometry(frame,radius,radius));
            dc.DrawImage(photo,new Rect(center.X-iw*fill/2,frame.Top+(h-ih*fill)*align,iw*fill,ih*fill));
            dc.Pop();dc.Pop();
            dc.PushOpacity(Motion.Ease((amount-.59)/.41)*(1-pull));
            dc.DrawText(caption,new Point((ActualWidth-caption.Width)/2,ActualHeight-45));
            dc.PushTransform(new TranslateTransform(ActualWidth-38,34));
            dc.DrawEllipse(closeFill,null,new Point(),17,17);
            dc.DrawGeometry(null,closeStroke,cross);
            dc.Pop();dc.Pop();
        }
    }

    internal partial class Program {
        PhotoStage photoStage;
        readonly HashSet<Row> roundErrors=new HashSet<Row>();
        readonly System.Windows.Threading.DispatcherTimer resultTimer=new System.Windows.Threading.DispatcherTimer();
        Viewbox navResult;
        int resultTab=-1;
        bool summary;
        void SetupSurfaces(){
            photoStage=Get<PhotoStage>("Photo");
            navResult=Get<Viewbox>("NavResult");
            navResult.SizeChanged+=(s,e)=>AlignResult();
            Get<Grid>("Filters").SizeChanged+=(s,e)=>AlignResult();
            navResult.IsEnabledChanged+=(s,e)=>ResumeResult();
            photoStage.IsVisibleChanged+=(s,e)=>ResumeResult();
            resultTimer.Tick+=(s,e)=>HideResult();
            win.Closed+=(s,e)=>resultTimer.Stop();
            navResult.MouseEnter+=(s,e)=>resultTimer.Stop();
            navResult.MouseLeave+=(s,e)=>ResumeResult();
            navResult.IsKeyboardFocusWithinChanged+=(s,e)=>ResumeResult();
            Click("ViewResult",()=>{
                int dest=resultTab;
                if(dest<0)return;
                HideResult();
                tabs[dest].IsChecked=true;
                tabs[dest].Focus();
                if(List.IsVisible && List.Items.Count>0)List.ScrollIntoView(List.Items[0]);
                else if(dest==0)Get<CardStrip>("Deck").JumpToStart();
            });
            Click("RetryRound",()=>{
                if(resultTab!=4 || pausingAll || closing)return;
                var retry=rows.Where(r=>roundErrors.Contains(r) && r.Tab==4).ToArray();
                HideResult();
                if(retry.Length>0)Enqueue(retry);
            });
            win.PreviewMouseLeftButtonUp+=(s,e)=>{
                if(Modal || photoStage.IsVisible || selecting || Get<DockPanel>("BulkTools").IsVisible)return;
                var src=e.OriginalSource as DependencyObject;
                while(src is Visual && src!=win){
                    if(src is ButtonBase)return;
                    if(src is FrameworkElement origin){
                        if(origin.Name=="CardPoster" || origin.Name=="Poster"){
                            if(origin.DataContext is Row row && row.CoverImage!=null){
                                var visual=(origin as Border)?.Background as ImageBrush;
                                var image=visual?.ImageSource as BitmapSource ?? row.CoverImage;
                                arrival?.Stop();
                                photoStage.Open(origin,row,image);
                                e.Handled=true;
                            }
                            return;
                        }
                    }
                    src=VisualTreeHelper.GetParent(src);
                }
            };
        }

        void AlignResult(){
            if(resultTab<0)return;
            var bar=Get<Grid>("Filters");
            var target=tabs[resultTab];
            double center=target.TranslatePoint(new Point(target.ActualWidth/2,0),bar).X;
            double x=Math.Min(center-navResult.ActualWidth/2,bar.ActualWidth-navResult.ActualWidth-5);
            ((TranslateTransform)navResult.RenderTransform).X=Math.Max(0,Math.Round(x));
        }
        void ResumeResult(){
            resultTimer.Stop();
            if(resultTab>=0 && navResult.IsEnabled && !photoStage.IsVisible && !navResult.IsMouseOver && !navResult.IsKeyboardFocusWithin)
                resultTimer.Start();
        }
        void MoveTabs(double y){
            var shift=(TranslateTransform)Get<Grid>("NavLine").RenderTransform;
            double from=shift.Y;
            shift.Y=y;
            shift.BeginAnimation(TranslateTransform.YProperty,Motion.Enabled?Motion.Tween(from,y,280):null);
        }
        void HideResult(){
            if(resultTab<0)return;
            resultTimer.Stop();
            resultTab=-1;
            navResult.IsHitTestVisible=false;
            if(navResult.IsKeyboardFocusWithin)tabs[tab].Focus();
            MoveTabs(0);
            double from=navResult.Opacity;
            navResult.Opacity=0;
            if(!Motion.Enabled){navResult.Visibility=Visibility.Collapsed;return;}
            var fade=Motion.Tween(from,0,140);
            fade.Completed+=(s,e)=>{if(resultTab<0)navResult.Visibility=Visibility.Collapsed;};
            navResult.BeginAnimation(UIElement.OpacityProperty,fade);
        }
        void ShowResult(int dest,string text){
            if(navResult==null || closing || selecting || Get<DockPanel>("BulkTools").IsVisible ||
                Get<Border>("SearchPanel").IsVisible || Get<DockPanel>("InputRow").IsVisible)return;
            bool opening=resultTab<0;
            bool change=resultTab!=dest;
            resultTab=dest;
            var viewResult=Btn("ViewResult");
            viewResult.Content=text;
            viewResult.ToolTip=dest==0?"查看队列":dest==4?"查看失败任务":"查看已完成任务";
            viewResult.Foreground=Motion.Paint(dest==4?"#FFB28F":"#C8F379");
            viewResult.Tag=dest==0?"\uE710":dest==4?"\uE7BA":"\uE73E";
            Show("RetryRound",dest==4);
            Btn("RetryRound").IsEnabled=!pausingAll;
            navResult.IsHitTestVisible=true;
            navResult.Visibility=Visibility.Visible;
            AlignResult();
            if(opening)MoveTabs(-11);
            if(change){
                navResult.BeginAnimation(UIElement.OpacityProperty,null);
                navResult.Opacity=1;
                if(Motion.Enabled)navResult.BeginAnimation(UIElement.OpacityProperty,Motion.Tween(0,1,240));
            }
            resultTimer.Interval=TimeSpan.FromMilliseconds(dest==4?6500:2900);
            ResumeResult();
        }
        void ReportRound(bool finished){
            summary=finished;
            int errors=roundErrors.Count;
            var parts=new List<string>();
            if(finished && done>0)parts.Add("完成 "+done+" 项");
            if(finished && skipped>0)parts.Add("跳过 "+skipped+" 项");
            if(errors>0)parts.Add("失败 "+errors+" 项");
            if(parts.Count>0)ShowResult(errors>0?4:3,string.Join("  ·  ",parts));
            else HideResult();
        }

        static Window LoadInterface(System.IO.Stream stream) {
            var ctx=new ParserContext{XamlTypeMapper=new XamlTypeMapper(new string[0])};
            ctx.XamlTypeMapper.AddMappingProcessingInstruction("urn:dazui","Qingzhou",typeof(Program).Assembly.FullName);
            return (Window)XamlReader.Load(stream,ctx);
        }
        void MarkTab(bool animate){
            var dock=Get<Grid>("Filters");
            var button=tabs[tab];
            if(button.ActualWidth<=0 || dock.ActualWidth<=0)return;
            var mark=Get<Border>("ActiveMark");
            double to=button.TranslatePoint(new Point(),dock).X+(button.ActualWidth-32)/2;
            var slide=(TranslateTransform)mark.RenderTransform;
            double from=slide.X;
            mark.Width=32;
            slide.X=to;
            slide.BeginAnimation(TranslateTransform.XProperty,animate && Motion.Enabled ? Motion.Tween(from,to,260):null);
        }
        bool noticeQueued;
        void SetupBrakeCounter(){
            string file=System.IO.Path.Combine(Files.Data,"刹车统计.json");
            var label=Label("BrokenCount");
            long count;
            try{count=Files.Read<long>(file);}
            catch(Exception){
                label.Text="—";
                label.ToolTip="无法读取刹车统计，原文件已保留";
                return;
            }
            label.Text=count.ToString("N0");
            Get<Grid>("Root").AddHandler(Brake.SnappedEvent,new RoutedEventHandler((s,e)=>{
                label.Text=(++count).ToString("N0");
                try{Files.Save(file,count);}
                catch(Exception){Tell("刹车统计未能保存，下载任务不受影响",true);}
            }));
        }
        void ArmMotion(){
            var disc=Get<Canvas>("Disc");
            var hover=new TranslateTransform();
            disc.RenderTransform=hover;
            void Hover(){
                var visible=Motion.Enabled && disc.IsVisible && win.WindowState!=WindowState.Minimized;
                if(!visible){hover.BeginAnimation(TranslateTransform.YProperty,null);return;}
                var loop=new DoubleAnimation(0,-8,TimeSpan.FromMilliseconds(1750)){
                    EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut},
                    AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever};
                Timeline.SetDesiredFrameRate(loop,24);
                hover.BeginAnimation(TranslateTransform.YProperty,loop);
            }
            disc.IsVisibleChanged+=(s,e)=>Hover();
            win.StateChanged+=(s,e)=>Hover();
            var panel=Get<Grid>("Filters");
            panel.SizeChanged+=(o,e)=>MarkTab(false);
            win.Loaded+=(o,e)=>{
                MarkTab(false);
                Motion.Arrive(Get<Grid>("Workbench"),16,350);
                Motion.Arrive(Get<Border>("EntryCard"),8,410);
            };
            foreach(string key in new[]{"Overlay","BulkTools","NormalTools","NewVersion","Empty","VideoOptions","FilesOptions","SoundOptions","LocationPanel","ConnectionPanel","ProxyTutorial"}){
                var target=Get<FrameworkElement>(key);
                target.IsVisibleChanged+=(o,e)=>{
                    if((bool)e.NewValue)Motion.Arrive(key=="Overlay"?Get<Border>("ModalCard"):target,key=="Overlay"?18:6);
                };
            }
            foreach(string key in new[]{"MoveOnImport","Monitor","Turbo","Daily","Adaptive","Safari","SkipCheck","Permanent","AddMetadata","AddChapters","AddCover"}){
                var toggle=Check(key);
                toggle.Click+=(o,e)=>{
                    if(!Motion.Enabled || !(toggle.Template?.FindName("thumb",toggle) is FrameworkElement dot))return;
                    var offset=new TranslateTransform();
                    dot.RenderTransform=offset;
                    offset.BeginAnimation(TranslateTransform.XProperty,Motion.Tween(toggle.IsChecked==true?-14:14,0,160));
                };
            }
            rows.CollectionChanged+=(o,e)=>{
                if(!List.IsVisible || e.Action!=System.Collections.Specialized.NotifyCollectionChangedAction.Add || !Motion.Enabled || noticeQueued)return;
                noticeQueued=true;
                List.Dispatcher.BeginInvoke(new Action(()=>{
                    noticeQueued=false;
                    if(List.IsVisible && arrival==null)Motion.Arrive(List,10,210);
                }),System.Windows.Threading.DispatcherPriority.Loaded);
            };
            var entry=Get<Border>("EntryCard");
            entry.IsKeyboardFocusWithinChanged+=(o,e)=>{
                if(!Motion.Enabled)return;
                var highlight=Get<Border>("FocusLine");
                double from=highlight.Opacity;
                highlight.Opacity=(bool)e.NewValue?1:0;
                highlight.BeginAnimation(UIElement.OpacityProperty,Motion.Tween(from,highlight.Opacity,230));
            };
        }
        LinkArrival arrival;
        void ShowArrival(Row row,Rect start){
            arrival?.Stop();
            var root=Get<Grid>("Root");
            var deck=Get<CardStrip>("Deck");
            bool card=deck.IsVisible && row!=feature;
            if(List.IsVisible)List.ScrollIntoView(row);
            else if(card)deck.JumpToStart();
            if(!Motion.Enabled || start.IsEmpty)return;
            root.UpdateLayout();
            FrameworkElement target;
            if(List.IsVisible)target=List.ItemContainerGenerator.ContainerFromItem(row) as FrameworkElement;
            else if(card)target=deck.ItemContainerGenerator.ContainerFromItem(row) as FrameworkElement;
            else target=Get<TextBlock>("HeroTitle");
            if(target==null || !target.IsVisible || target.ActualWidth<20 || target.ActualHeight<(card?70:1))return;
            arrival=new LinkArrival(root,start,target,card);
            arrival.Finished+=()=>arrival=null;
            if(card)arrival.MakeRoom(deck);
        }
        void AnimatePause(Button button){
            if(button==null || !button.IsEnabled || !(button.Template?.FindName("pause",button) is Brake pedal))return;
            if((button.Tag as string)=="\uE769")pedal.Press(button.Template.FindName("play",button) as Path);
            else pedal.Stop();
        }
        Button RowButton(Row row){
            if(feature==row && Btn("HeroAct").IsVisible)return Btn("HeroAct");
            var host=List.IsVisible?List:Get<CardStrip>("Deck");
            var container=host.ItemContainerGenerator.ContainerFromItem(row) as ListBoxItem;
            Button Find(DependencyObject o){
                if(o is Button b && (b.Name=="Act" || b.Name=="CardAct"))return b;
                for(int i=0;i<VisualTreeHelper.GetChildrenCount(o);i++){
                    var found=Find(VisualTreeHelper.GetChild(o,i));if(found!=null)return found;
                }
                return null;
            }
            return container==null?null:Find(container);
        }
    }
}
