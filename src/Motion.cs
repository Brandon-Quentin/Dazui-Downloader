using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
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
    public sealed class Brake : FrameworkElement {
        public static readonly DependencyProperty TouchProperty=DependencyProperty.Register("Touch",typeof(bool),typeof(Brake),
            new PropertyMetadata(false,(o,e)=>((Brake)o).Approach((bool)e.NewValue)));
        public static readonly DependencyProperty ContactProperty=DependencyProperty.Register("Contact",typeof(double),typeof(Brake),
            new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty PhaseProperty=DependencyProperty.Register("Phase",typeof(double),typeof(Brake),
            new FrameworkPropertyMetadata(-1d,FrameworkPropertyMetadataOptions.AffectsRender,(o,e)=>((Brake)o).flight?.InvalidateVisual()));
        public static readonly DependencyProperty PlayingProperty=DependencyProperty.Register("Playing",typeof(bool),typeof(Brake));
        public bool Touch {get=>(bool)GetValue(TouchProperty);set=>SetValue(TouchProperty,value);}
        public double Contact {get=>(double)GetValue(ContactProperty);set=>SetValue(ContactProperty,value);}
        public double Phase {get=>(double)GetValue(PhaseProperty);set=>SetValue(PhaseProperty,value);}
        public bool Playing {get=>(bool)GetValue(PlayingProperty);private set=>SetValue(PlayingProperty,value);}
        double approach;
        Path nextIcon;
        const int DurationMs=1600;
        const double Snap=.14, Release=Snap+.018, FadeStart=.825, Reveal=.86;
        // Instrument-cluster pictogram. The sole and tread are cutouts, so they stay
        // legible on the normal, hover and selected button backgrounds.
        static readonly Brush day=Motion.Paint("#17574A"),night=Motion.Paint("#D5FDE8"),
            green=Motion.Paint("#008455"),lit=Motion.Paint("#ACFF70"),
            amber=Motion.Paint("#BD5700"),warning=Motion.Paint("#FFBC42");
        static readonly Geometry arcs=Motion.Shape("M13,22 A50,50 0 0 0 13,78 M87,22 A50,50 0 0 1 87,78");
        static readonly Point pivot=new Point(80,11),mass=new Point(69,55),face=new Point(54,57);
        const double PadAngle=-44;
        static readonly Point contactEdge=face+new RotateTransform(PadAngle).Value.Transform(new Vector(18,0));
        static readonly Point heel=new Point(27,83);
        static readonly Point floorLeft=new Point(11,84),floorRight=new Point(38,84);
        static readonly Geometry leg=Motion.Shape("M-9,-31 H9 V-2 H-9Z");
        static readonly Geometry shoe=Motion.Shape("M0,0 V-22 Q0,-26 4,-25 Q16,-21 21,-27 Q24,-29 28,-26 L37,-19 Q43,-16 49,-17 Q62,-19 66,-11 L66,-7 Q66,0 60,0 H0Z M7,-10 Q23,-12 39,-10 L58,-11 V-7 Q45,-5 35,-6 Q20,-8 7,-6Z");
        static readonly Geometry mount=Motion.Shape("M62,0 H91 V10 H88 L85,17 H75 L72,12 H63Z");
        const string cut="M74,26 L78,22 L82,28 L86,22 L89,25 ";
        static readonly Geometry stub=Motion.Shape(cut+"L86,10 H74Z");
        static readonly Geometry arm=Motion.Shape(cut+"Q95,51 72,67 L63,61 Q80,47 74,26Z");
        static readonly Geometry split=Motion.Shape(cut);
        static readonly Geometry impact=Motion.Shape("M64,18 L57,10 M61,28 L51,29 M92,27 L98,19");
        static readonly Geometry pad=Motion.Shape("F0 M-17,0 H17 Q23,0 23,6 V15 Q23,21 17,21 H-17 Q-23,21 -23,15 V6 Q-23,0 -17,0Z M-15,5 H-10 V16 H-15Z M-3,5 H2 V16 H-3Z M9,5 H14 V16 H9Z");
        static readonly Pen dayArc=Motion.Line(day,5.1),nightArc=Motion.Line(night,5.1),
            greenArc=Motion.Line(green,5.1),litArc=Motion.Line(lit,5.1),
            amberArc=Motion.Line(amber,5.1),warningArc=Motion.Line(warning,5.1);
        static readonly Pen halo=Motion.Line(Motion.Paint("#EBFFFFFF"),5);
        static readonly Pen breakLine=Motion.Line(Motion.Paint("#FFF5D6"),4),
            darkBreak=Motion.Line(Motion.Paint("#143D34"),4);
        static void DrawLever(DrawingContext c,Brush color,bool detached){
            if(detached)c.DrawGeometry(null,halo,arm);
            c.DrawGeometry(color,null,arm);
            c.PushTransform(new TranslateTransform(face.X,face.Y));
            c.PushTransform(new RotateTransform(PadAngle));
            if(detached)c.DrawGeometry(null,halo,pad);
            c.DrawGeometry(color,null,pad);
            c.Pop();c.Pop();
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
                start=source.TranslatePoint(new Point((source.ActualWidth-size)/2+unit*(14+.74*p.X),
                    (source.ActualHeight-size)/2+unit*(10+.81*p.Y)),root);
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
                c.PushTransform(new ScaleTransform(.74*scale,.81*scale));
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
            bool dark=TemplatedParent is Button button && button.Name=="DetailAction";
            double phase=Phase,fade=Motion.Ease((phase-FadeStart)/(.96-FadeStart));
            if(fade<1){
                c.PushOpacity(1-fade);
                Draw(c,Playing?approach:Contact,phase,dark);
                c.Pop();
            }
            if(phase>Reveal && nextIcon?.Visibility!=Visibility.Visible){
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
            var lamp=fault?(dark?warningArc:amberArc):
                engaged?(dark?litArc:greenArc):(dark?nightArc:dayArc);
            var metal=lamp.Brush;
            c.DrawGeometry(null,lamp,arcs);
            c.PushTransform(new TranslateTransform(14,10));
            c.PushTransform(new ScaleTransform(.74,.81));
            c.DrawGeometry(metal,null,mount);
            c.PushTransform(hinge);
            c.DrawGeometry(metal,null,stub);
            if(t<Release)c.DrawRectangle(metal,null,new Rect(76,21,11,8));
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
                c.DrawGeometry(null,lamp,impact);
                c.Pop();c.Pop();
            }
            // The heel is the local origin of the shoe. Only the toe moves through the stroke.
            c.DrawLine(lamp,floorLeft,floorRight);
            var support=hinge.Transform(contactEdge)-heel;
            double loaded=Math.Atan2(support.Y,support.X)*180/Math.PI;
            const double rest=-61;
            double pitch=rest+(loaded-rest)*contact;
            // When the lever breaks the foot follows through briefly before lifting off.
            double follow=Ease(Release,.075);
            double back=Ease(Release+.075,.255);
            pitch+=12*follow;
            pitch+=(rest-pitch)*back;
            var ankle=heel+new RotateTransform(pitch).Value.Transform(new Vector(14,-16));
            c.PushTransform(new TranslateTransform(ankle.X,ankle.Y));
            c.PushTransform(new RotateTransform(-8+7*load*(1-back)));
            c.DrawGeometry(metal,null,leg);
            c.Pop();c.Pop();
            c.PushTransform(new TranslateTransform(heel.X,heel.Y));
            c.PushTransform(new RotateTransform(pitch));
            c.DrawGeometry(metal,null,shoe);
            c.Pop();c.Pop();
            c.Pop();c.Pop();
        }
    }

    // A finite set of cubic contours is cached at layout time. Only the light
    // travelling along the contours moves, independent of queue length.
    public sealed class Slipstream : FrameworkElement {
        public static readonly DependencyProperty PhaseProperty=DependencyProperty.Register("Phase",typeof(double),typeof(Slipstream),
            new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
        public double Phase {get=>(double)GetValue(PhaseProperty);set=>SetValue(PhaseProperty,value);}
        public static readonly DependencyProperty LiveProperty=DependencyProperty.Register("Live",typeof(bool),typeof(Slipstream),
            new PropertyMetadata(false,(o,e)=>((Slipstream)o).Run()));
        public bool Live {get=>(bool)GetValue(LiveProperty);set=>SetValue(LiveProperty,value);}
        readonly DrawingGroup landscape=new DrawingGroup();
        readonly Point[][] lights=new Point[6][];
        static readonly Brush lime=Motion.Paint("#DBFF96"),mist=Motion.Paint("#B1FFE0");
        static LinearGradientBrush Gradient(string[] colors,double[] stops){
            var g=new LinearGradientBrush{StartPoint=new Point(0,.5),EndPoint=new Point(1,.5)};
            for(int n=0;n<colors.Length;n++)g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(colors[n]),stops[n]));
            g.Freeze();return g;
        }
        public Slipstream(){
            IsHitTestVisible=false;
            var sun=Gradient(new[]{"#00106340","#3779CF92","#F0CCFF70","#CF93F593","#080D886B","#000D886B"},new[]{0d,.22,.47,.59,.83,1});
            var water=Gradient(new[]{"#00004E4B","#428FD7CB","#B537B597","#409ED6A7","#0010362C"},new[]{0d,.31,.44,.67,1});
            using(var dc=landscape.Open()){
                for(int i=0;i<36;i++){
                    double r=i/35d;
                    var f=new PathFigure{StartPoint=new Point(-50,176+37*r),IsFilled=false};
                    f.Segments.Add(new BezierSegment(new Point(209,75-95*r),new Point(280,225-67*r),new Point(456,83+36*r),true));
                    f.Segments.Add(new BezierSegment(new Point(619,-48+131*r),new Point(647,-51-204*r),new Point(1020,34+126*r),true));
                    var path=new PathGeometry(new[]{f});path.Freeze();
                    if(i%6==3){
                        var line=lights[i/6]=new Point[401];
                        for(int k=0;k<line.Length;k++)path.GetPointAtFractionLength(k/400d,out line[k],out _);
                    }
                    bool main=i==5 || i==6 || i==24 || i==27;
                    if(main){
                        dc.PushOpacity(.07);dc.DrawGeometry(null,Motion.Line(sun,10),path);dc.Pop();
                    }
                    dc.PushOpacity(main ? .98 : .22+.34*Math.Pow(Math.Cos(.34*i),2));
                    dc.DrawGeometry(null,Motion.Line(i<16?sun:water,main?1.9:.86),path);
                    dc.Pop();
                }
            }
            landscape.Freeze();
            IsVisibleChanged+=(s,e)=>Run();
            Unloaded+=(s,e)=>BeginAnimation(PhaseProperty,null);
        }
        public void Run(){
            double p=Phase;Phase=p;
            var stretch=RenderTransform as ScaleTransform;
            if(stretch==null || stretch.IsFrozen){
                RenderTransformOrigin=new Point(.46,.43);
                RenderTransform=stretch=new ScaleTransform(1,1);
            }
            if(!Motion.Enabled || !IsVisible || !IsLoaded || Window.GetWindow(this)?.WindowState==WindowState.Minimized){
                BeginAnimation(PhaseProperty,null);
                stretch.BeginAnimation(ScaleTransform.ScaleYProperty,null);
                return;
            }
            var pulse=new DoubleAnimation(.94,1.10,TimeSpan.FromSeconds(Live?2.6:5.5)){
                AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}};
            Timeline.SetDesiredFrameRate(pulse,Live?30:20);
            stretch.BeginAnimation(ScaleTransform.ScaleYProperty,pulse);
            var a=new DoubleAnimation(p,p+1,TimeSpan.FromSeconds(Live?3.7:11)){RepeatBehavior=RepeatBehavior.Forever};
            Timeline.SetDesiredFrameRate(a,Live?30:20);
            BeginAnimation(PhaseProperty,a);
        }
        protected override void OnRender(DrawingContext c){
            if(ActualWidth<1||ActualHeight<1)return;
            c.PushTransform(new ScaleTransform(ActualWidth/1000,ActualHeight/210));
            c.DrawDrawing(landscape);
            for(int j=0;j<6;j++){
                var lane=lights[j];double t=(Phase+j*.176)%1;
                Point At(double fraction) {
                    double idx=Math.Max(0,fraction)*400;
                    int k=(int)idx;
                    return lane[k]+(lane[Math.Min(k+1,400)]-lane[k])*(idx-k);
                }
                c.PushOpacity(Motion.Clamp(Math.Min(t,1-t)*4)*(Live?1:.7));
                for(int n=0;n<8;n++){
                    double a=Math.Max(0,t-.006*n);
                    var point=At(a);var last=At(a-.006);
                    c.PushOpacity(1-n*.12);
                    c.DrawLine(j<3?Glow:Soft,last,point);
                    c.Pop();
                }
                c.Pop();
            }
            c.Pop();
        }
        static readonly Pen Glow=Motion.Line(lime,1.65),Soft=Motion.Line(mist,1.3);
    }

    // V800 side elevation in a 300 x 102 space, facing the direction of travel.
    // The body and the two identical wheel faces are shared by all visible rows.
    internal static class V800 {
        static readonly Brush black=Motion.Paint("#141317"),silver=Motion.Paint("#E5E5E8"),
            glint=Motion.Paint("#F5E1CB"),brake=Motion.Paint("#FA3D27"),running=Motion.Paint("#FFFAED");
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
                c.DrawGeometry(glass,Motion.Line(silver,3.2),Motion.Shape("M34 32 L41 14 Q43 7 54 7 H146 Q178 7 196 16 L234 35 Q237 38 231 38 L35 34Z"));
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
        internal static void Draw(DrawingContext c,double x,double road,double width,bool stopped){
            double scale=width/300,angle=x/(21*scale)*180/Math.PI;
            c.PushTransform(new TranslateTransform(x,road-102*scale));
            c.PushTransform(new ScaleTransform(scale,scale));
            c.DrawDrawing(body);
            c.DrawRoundedRectangle(brake,null,new Rect(2,39,stopped?10:6,stopped?23:14),2,2);
            c.DrawRoundedRectangle(stopped?silver:running,null,new Rect(279,47,17,5),2,2);
            void Axle(double at){
                c.PushTransform(new TranslateTransform(at,81));
                c.PushTransform(new RotateTransform(angle));
                c.DrawDrawing(wheel);
                c.Pop();c.Pop();
            }
            Axle(59);Axle(246.3);
            c.Pop();c.Pop();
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
        public ProgressStrip(){
            DataContextChanged+=(o,e)=>{
                BeginAnimation(PositionProperty,null);
                Position=e.NewValue is Row row?row.Fraction:Fraction;
            };
        }
        void Change(double v){
            double old=Position;Position=v;
            bool interpolate=State=="下载中" && IsVisible && Motion.Enabled && v>old && v-old<.5;
            BeginAnimation(PositionProperty,interpolate?Motion.Tween(old,v,460):null);
        }
        static readonly Brush rest=Motion.Paint("#DDE5E0");
        protected override void OnRender(DrawingContext c){
            double w=ActualWidth,h=Math.Min(5,ActualHeight);if(h<1 || w<5)return;
            bool showCar=w>=62 && (State=="下载中" || State=="已暂停" || State=="暂停中");
            double y=showCar?ActualHeight-h:(ActualHeight-h)/2;
            double progress=Motion.Clamp(Position);
            int count=Math.Max(1,(int)(w/6));
            double step=(w-3)/count,width=step-1.45;
            c.PushTransform(new TranslateTransform(0,y));
            c.PushTransform(new SkewTransform(-19,0,0,h));
            for(int i=0;i<count;i++){
                var b=new Rect(i*step,0,width,h);
                double p=progress*count-i;
                c.DrawRoundedRectangle(p>=1?Ink:rest,null,b,.85,.85);
                if(p>0 && p<1)c.DrawRectangle(Ink,null,new Rect(b.X,0,p*width,h));
            }
            c.Pop();c.Pop();
            if(showCar){
                double size=Math.Min(Math.Min(60,w*.52),(y-.5)*300/102);
                if(size>0)V800.Draw(c,(w-size)*progress,y,size,State!="下载中");
            }
        }
    }

    internal partial class Program {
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
            double to=button.TranslatePoint(new Point(),dock).X+1;
            var slide=(TranslateTransform)mark.RenderTransform;
            double from=slide.X;
            mark.Width=Math.Max(1,button.ActualWidth-2);
            slide.X=to;
            slide.BeginAnimation(TranslateTransform.XProperty,animate && Motion.Enabled ? Motion.Tween(from,to,260):null);
        }
        bool noticeQueued;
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
                Get<Slipstream>("Flow").Run();
                Motion.Arrive(Get<Grid>("Workbench"),16,350);
                Motion.Arrive(Get<Border>("EntryCard"),8,410);
            };
            win.StateChanged+=(o,e)=>Get<Slipstream>("Flow").Run();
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
                    if(List.IsVisible)Motion.Arrive(List,10,210);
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
        void AnimatePause(Button button){
            if(button==null || !button.IsEnabled || !(button.Template?.FindName("pause",button) is Brake pedal))return;
            if((button.Tag as string)=="\uE769")pedal.Press(button.Template.FindName("play",button) as Path);
            else pedal.Stop();
        }
        Button RowButton(Row row){
            var container=List.ItemContainerGenerator.ContainerFromItem(row) as ListBoxItem;
            Button Find(DependencyObject o){
                if(o is Button b && b.Name=="Act")return b;
                for(int i=0;i<VisualTreeHelper.GetChildrenCount(o);i++){
                    var found=Find(VisualTreeHelper.GetChild(o,i));if(found!=null)return found;
                }
                return null;
            }
            return container==null?null:Find(container);
        }
    }
}
