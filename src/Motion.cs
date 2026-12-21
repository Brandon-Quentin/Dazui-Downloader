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
    // Shoe and lever share a hinge until the frame at which the shear pin breaks.
    public sealed class Brake : FrameworkElement {
        public static readonly DependencyProperty TouchProperty=DependencyProperty.Register("Touch",typeof(bool),typeof(Brake),
            new PropertyMetadata(false,(o,e)=>((Brake)o).Approach((bool)e.NewValue)));
        public static readonly DependencyProperty ContactProperty=DependencyProperty.Register("Contact",typeof(double),typeof(Brake),
            new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty PhaseProperty=DependencyProperty.Register("Phase",typeof(double),typeof(Brake),
            new FrameworkPropertyMetadata(-1d,FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty PlayingProperty=DependencyProperty.Register("Playing",typeof(bool),typeof(Brake));
        public bool Touch {get=>(bool)GetValue(TouchProperty);set=>SetValue(TouchProperty,value);}
        public double Contact {get=>(double)GetValue(ContactProperty);set=>SetValue(ContactProperty,value);}
        public double Phase {get=>(double)GetValue(PhaseProperty);set=>SetValue(PhaseProperty,value);}
        public bool Playing {get=>(bool)GetValue(PlayingProperty);private set=>SetValue(PlayingProperty,value);}
        double approach;
        Path nextIcon;
        const int DurationMs=1600;
        const double Snap=.20, FadeStart=.825, Reveal=.86;
        static readonly Brush ink=Motion.Paint("#102827"),shine=Motion.Paint("#C4FF75"),
            snow=Motion.Paint("#FAFFF8"),frost=Motion.Paint("#C8D9D2"),rubber=Motion.Paint("#32564E"),
            shade=Motion.Paint("#162924");
        static readonly Brush heel=Motion.Paint("#0B2022"),soleBand=Motion.Paint("#DBFF60"),
            padDark=Motion.Paint("#174F4D"),padBright=Motion.Paint("#58C3AD");
        static readonly Geometry leg=Motion.Shape("M-3,-23 L11,-44 L28,-36 L14,-19 Z");
        static readonly Geometry cuff=Motion.Shape("M11,-52 L33,-39 L26,-28 L4,-40Z");
        static readonly Geometry shoe=Motion.Shape("M-9,-12 L-9,-25 Q-9,-31 -4,-30 Q3,-23 10,-29 L13,-31 Q15,-31 17,-27 L30,-24 Q35,-22 45,-24 Q60,-25 60,-13 L57,-8 H-7 Q-10,-8 -9,-12Z");
        static readonly Geometry sole=Motion.Shape("M-9,-14 L3,-15 Q15,-14 21,-15 Q31,-17 42,-15 Q51,-15 59,-17 L59,-11 Q58,-7 49,-7 L19,-7 Q12,-9 5,-7 H-8Z");
        static readonly Geometry collar=Motion.Shape("M15,-26 L11,-21 M22,-23 L18,-18");
        // Fixed upper bracket. The neck and arm meet along the same fracture line.
        static readonly Geometry mount=Motion.Shape("M62,5 H96 V12 H90 L88,17 Q81,26 73,17 L71,12 H62 Z");
        static readonly Geometry stub=Motion.Shape("M75,14 H86 V23 L82,20 L80,25 L78,21 L75,23 Z");
        static readonly Geometry arm=Motion.Shape("M75,23 L78,21 L80,25 L82,20 L86,23 L86,40 Q86,50 77,58 L61,73 L55,66 L69,51 Q75,46 75,37 Z");
        static readonly Geometry split=Motion.Shape("M75,23 L78,21 L80,25 L82,20 L86,23");
        static readonly Pen splitLight=Motion.Line(soleBand,3.5),splitDark=Motion.Line(ink,3.5);
        static readonly Geometry plate=Motion.Shape("M-24,-4 Q-24,-8 -19,-8 H19 Q24,-8 24,-4 V5 Q24,9 19,9 H-19 Q-24,9 -24,5Z");
        static readonly Geometry tread=Motion.Shape("M-13,-3 L-16,4 M-3,-3 L-6,4 M7,-3 L4,4 M17,-3 L14,4");
        static readonly Pen treadPen=Motion.Line(padBright,3.4),seam=Motion.Line(snow,3.5),footEdge=Motion.Line(heel,2.5),laces=Motion.Line(rubber,3.1);
        static readonly Point pivot=new Point(80.5,14);
        public Brake(){
            IsHitTestVisible=false;SnapsToDevicePixels=false;
            DataContextChanged+=(s,e)=>Stop();
            Unloaded+=(s,e)=>Stop();
        }
        internal void Stop(){
            if(!Playing)return;
            Playing=false;
            BeginAnimation(PhaseProperty,null);
            nextIcon?.BeginAnimation(OpacityProperty,null);
            nextIcon=null;
        }
        // Keep the effect inside the button even when the task immediately switches to Resume.
        internal void Press(Path play){
            Stop();
            if(!Motion.Enabled || !IsVisible)return;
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
            BeginAnimation(ContactProperty,Motion.Enabled?Motion.Tween(from,touch?1:0,touch?160:205):null);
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
            bool hit=t>=0,broken=t>=Snap;
            double press=Motion.Ease((t-.035)/.135);
            double travel=hit?touch+(1-touch)*Motion.Ease(t/.06):touch;
            double crack=Motion.Ease((t-.145)/.055)*(1-Motion.Ease((t-Snap)/.12));
            // The joint opens quickly. The detached lever tips, settles, then remains visible.
            double drop=Motion.Clamp((t-Snap)/.235);
            double fall=.55*Motion.Ease((t-Snap)/.09)+.45*drop*drop;
            double bounce=Motion.Clamp((t-Snap-.235)/.115);
            double lift=4*bounce*(1-bounce);
            double angle=-17*press;
            var baseInk=dark?frost:ink;
            var pad=dark?padBright:padDark;
            c.DrawGeometry(baseInk,null,mount);
            var hinge=new RotateTransform(angle,pivot.X,pivot.Y);
            c.PushTransform(hinge);
            c.DrawGeometry(baseInk,null,stub);
            if(!broken)c.DrawRectangle(baseInk,null,new Rect(75,19,11,8));
            c.Pop();
            c.DrawEllipse(dark?shade:snow,null,pivot,3.4,3.4);
            // Rotate about the pad to keep both faces of the break inside the icon.
            var center=hinge.Transform(new Point(55,64));
            c.PushTransform(new TranslateTransform(-11*fall,10*fall-2*lift));
            c.PushTransform(new RotateTransform(27*fall-3*lift,center.X,center.Y));
            c.PushTransform(hinge);
            c.DrawGeometry(baseInk,null,arm);
            if(crack>0){
                c.PushOpacity(crack);
                c.DrawGeometry(null,dark?splitDark:splitLight,split);
                c.Pop();
            }
            c.PushTransform(new TranslateTransform(55,64));
            c.PushTransform(new RotateTransform(-42));
            c.DrawGeometry(pad,null,plate);
            c.DrawGeometry(null,dark?laces:treadPen,tread);
            c.Pop();c.Pop();c.Pop();c.Pop();c.Pop();

            // Align the front of the outsole with the pad. The calf approaches from above-left.
            double recoil=Motion.Ease((t-Snap-.018)/.15)-.17*Motion.Ease((t-Snap-.168)/.165);
            double offset=(1-travel)*10+recoil*15;
            c.PushTransform(new TranslateTransform(-offset,-offset));
            c.PushTransform(hinge);
            c.PushTransform(new TranslateTransform(55,64));
            c.PushTransform(new RotateTransform(-42+recoil*16));
            c.PushTransform(new TranslateTransform(-27,-.6));
            c.PushTransform(new ScaleTransform(.89,.89));
            c.DrawGeometry(dark?frost:rubber,null,leg);
            c.DrawGeometry(dark?shine:ink,null,cuff);
            c.DrawGeometry(dark?snow:ink,footEdge,shoe);
            c.DrawGeometry(soleBand,footEdge,sole);
            c.DrawGeometry(null,dark?laces:seam,collar);
            c.Pop();c.Pop();c.Pop();c.Pop();c.Pop();c.Pop();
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
