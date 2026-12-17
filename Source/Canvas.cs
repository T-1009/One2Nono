using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Collections.Generic;

sealed class Canvas : IDisposable {
    public const int W=620,H=364;
    public static readonly RectangleF Switch=new RectangleF(414,56,120,38),Menu=new RectangleF(540,56,46,38);
    public bool second,hover,quiet;
    public float gazeX,gazeY; public bool lights=true;
    public readonly Bitmap[] skins=new Bitmap[2];
    public readonly Live data;
    public Canvas(Live live){data=live;SetPitch(0);}
    Bitmap keyboard;
    bool cachedSecond; int cachedPitch=-1;
    readonly Dictionary<float,Font> fonts=new Dictionary<float,Font>();
    readonly StringFormat center=new StringFormat(StringFormat.GenericTypographic){Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap | StringFormatFlags.NoClip};
    public void Dispose(){
        foreach(Font f in fonts.Values)f.Dispose();
        center.Dispose();foreach(Bitmap b in skins) if(b!=null)b.Dispose();
        if(keyboard!=null)keyboard.Dispose();
    }
    public void SetSkin(int id, Bitmap skin){if(skins[id]!=null)skins[id].Dispose();skins[id]=skin;}
    static Color C(int hex){return Color.FromArgb(unchecked((int)0xff000000) | hex);}
    static Color A(int hex,int alpha){return Color.FromArgb(alpha,C(hex));}
    Color ink{get{return C(second?0x533742:0x4B3948);}}
    Color tint{get{return C(second?0xe2d6ff:0xffcfdb);}}
    Color pop{get{return C(second?0x9154dc:0xe44e7c);}}
    Color light{get{return C(second?0xfff4e8:0xfff8f3);}}
    static GraphicsPath Box(float x,float y,float w,float h,float rad){
        float d=Math.Min(Math.Min(w,h),2*rad);
        GraphicsPath p=new GraphicsPath();
        p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
        p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();
        return p;
    }
    static void Round(Graphics g,float x,float y,float w,float h,float r,Color fill,Color? stroke=null,float line=1){
        using(var p=Box(x,y,w,h,r)){
            using(var b=new SolidBrush(fill))g.FillPath(b,p);
            if(stroke.HasValue)using(Pen pen=new Pen(stroke.Value,line))g.DrawPath(pen,p);
        }
    }
    static void Dot(Graphics g,float x,float y,float r,Color c){
        using(var b=new SolidBrush(c))g.FillEllipse(b,x-r,y-r,r*2,r*2);
    }
    static void Bar(Graphics g,float x,float y,float x2,float y2,Color color,float width) {
        using(var p=new Pen(color,width)){p.StartCap=p.EndCap=LineCap.Round;g.DrawLine(p,x,y,x2,y2);}
    }
    Font FontFor(float size){
        Font f;if(!fonts.TryGetValue(size,out f)){
            f=new Font(size>=12?"Microsoft YaHei UI":"Segoe UI",size,FontStyle.Bold,GraphicsUnit.Pixel);fonts.Add(size,f);
        }return f;
    }
    void Text(Graphics g,string txt,float size,float x,float y,float width,float height,Color color){
        using(var b=new SolidBrush(color))g.DrawString(txt,FontFor(size),b,new RectangleF(x,y,width,height),center);
    }
    static void Setup(Graphics g, float scale) {
        g.PageUnit=GraphicsUnit.Pixel;g.SmoothingMode=SmoothingMode.AntiAlias;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.ScaleTransform(scale,scale);
    }
    const float BoardCenter=258f, FarY=209f, MidY=278f, Lens=690f, BoardTop=214f;
    static readonly float[] AngleSin={.5591929f,.7547096f,.8829476f};
    static readonly float[] AngleCos={.8290376f,.6560590f,.4694716f};
    public int Pitch {get;private set;}
    public void SetPitch(int mode){Pitch=Math.Max(0,Math.Min(2,mode));}
    static float Depth(float y,int mode){return 1f-(y-MidY)*AngleCos[mode]/Lens;}
    public static PointF ProjectKeyPoint(float x,float y,int mode=1){
        float d=Depth(y,mode);
        return new PointF(BoardCenter+.95f*(x-BoardCenter)/d,
            BoardTop+AngleSin[mode]*(y-FarY)/d);
    }
    public PointF KeyCenter(Cap c){return ProjectKeyPoint(c.X,c.Y,Pitch);}
    void BoardRound(Graphics g,float x,float y,float w,float h,float r,Color fill,Color? stroke=null,float line=1,float face=0){
        using(var flat=Box(x,y,w,h,r)){
            flat.Flatten(null,.24f);
            var points=flat.PathPoints;
            for(int i=0;i<points.Length;i++){
                points[i]=ProjectKeyPoint(points[i].X,points[i].Y,Pitch);
                points[i].Y+=face;
            }
            using(var path=new GraphicsPath(points,flat.PathTypes)){
                using(var b=new SolidBrush(fill))g.FillPath(b,path);
                if(stroke.HasValue)using(var p=new Pen(stroke.Value,line)){p.LineJoin=LineJoin.Round;g.DrawPath(p,path);}
            }
        }
    }
    void ProjectedCap(Graphics g,Cap c,bool on){
        var saved=g.Save();
        float z=Depth(c.Y,Pitch), slope=AngleCos[Pitch]/Lens;
        float ax=.95f/z, bx=.95f*(c.X-BoardCenter)*slope/(z*z);
        float localRise=AngleSin[Pitch]*(z+(c.Y-FarY)*slope)/(z*z);
        var target=KeyCenter(c);
        using(var m=new Matrix(ax,0,bx,localRise,target.X-ax*c.X-bx*c.Y,target.Y-localRise*c.Y)){
            g.MultiplyTransform(m);Key(g,c,on);
        }
        g.Restore(saved);
    }

    void Key(Graphics g,Cap c,bool on){
        RectangleF r=c.box;
        Color face=on?pop:c.bright?tint:light;
        Color print=on?Color.White:ink;
        float y=r.Y+(on?1.3f:0);
        if(!on)Round(g,r.X,r.Y+2,r.Width,r.Height-1,3.7f,A(second?0x755d99:0x874c66,135));
        else Round(g,r.X-1.6f,r.Y-1,r.Width+3,r.Height+2.6f,4,C(0xfff9c6));
        Round(g,r.X,y,r.Width,r.Height-1.7f,3.2f,face,on?ink:A(0x80646f,105),on?1.25f:.68f);
        string s=c.legend;
        if(s==""){
            float x=c.X;Bar(g,x-13,y+8,x+13,y+8,print,1.6f);Dot(g,x,y+8,2.8f,print);return;
        }
        float size=s.Length==1?(s[0]>128?11.2f:10.8f):s.Length==2?9.5f:(r.Width<27?7.65f:9.05f);
        Text(g,s,size,r.X-1,y-.7f,r.Width+2,r.Height-.8f,print);
    }
    void Base(Graphics g,int width,int height,float scale) {
        if(keyboard==null||keyboard.Width!=width||cachedSecond!=second||cachedPitch!=Pitch){
            if(keyboard!=null)keyboard.Dispose();
            keyboard=new Bitmap(width,height,PixelFormat.Format32bppPArgb);
            cachedSecond=second;cachedPitch=Pitch;
            using(Graphics k=Graphics.FromImage(keyboard)){
                Setup(k,scale);
                BoardRound(k,13,209,490,137,15,A(0x36253f,48),null,1,Pitch==0?16:12);
                BoardRound(k,13,209,490,137,15,C(second?0x9682b5:0xb78c9e),ink,3,Pitch==0?12:8);
                BoardRound(k,13,209,490,137,14,C(second?0xc7b7dd:0xe4b9c7),ink,3.6f);
                BoardRound(k,17,213,482,128,10,C(second?0xece3fa:0xf9dbe2),A(0xffffff,146),1.3f);
                foreach(Cap c in data.caps)ProjectedCap(k,c,false);

            }
        }
        GraphicsState s=g.Save();g.ResetTransform();g.DrawImageUnscaled(keyboard,0,0);g.Restore(s);
    }
    void Underlight(Graphics g){
        if(!lights)return;
        var a=ProjectKeyPoint(28,346,Pitch);
        var b=ProjectKeyPoint(488,346,Pitch);
        float y=a.Y+(Pitch==0?12:8);
        Color left=C(second?0xa094ff:0xff81aa),mid=C(second?0xd29bff:0xffa58d),right=C(second?0x82eaff:0xffc99c);
        using(var brush=new LinearGradientBrush(new PointF(a.X,y),new PointF(b.X,y),left,right)){
            for(int i=0;i<3;i++){
                int alpha=i==0?24:i==1?74:215;
                brush.InterpolationColors=new ColorBlend{
                    Colors=new[]{Color.FromArgb(alpha,left),Color.FromArgb(alpha,mid),Color.FromArgb(alpha,right)},
                    Positions=new[]{0f,.49f,1f}
                };
                using(var p=new Pen(brush,i==0?15:i==1?7:2.5f)){
                    p.StartCap=p.EndCap=LineCap.Round;
                    g.DrawLine(p,a.X,y,b.X,y);
                }
            }
        }
    }
    void KeyLights(Graphics g,long now){
        if(!lights||quiet||!data.enabled)return;
        foreach(Cap c in data.caps){
            if(c.until<=0||!c.down&&now>=c.until+110)continue;
            float strength=c.down?1f:Math.Min(1f,Math.Max(0f,(c.until+110-now)/110f));
            var p=KeyCenter(c);
            float rx=Math.Max(14,Math.Min(42,c.box.Width*.54f+6)), ry=12;
            Color tone=C(second?0x9e62ff:0xff4d93);
            using(var path=new GraphicsPath()){
                path.AddEllipse(p.X-rx,p.Y-ry,2*rx,2*ry);
                using(var light=new PathGradientBrush(path)){
                    light.CenterColor=Color.FromArgb((int)(235*strength),tone);
                    light.SurroundColors=new[]{Color.FromArgb(0,tone)};
                    g.FillPath(light,path);
                }
            }
        }
    }

    void Mouse(Graphics g,long now,float x,float y){
        var st=g.Save();g.TranslateTransform(x,y);
        bool l=data.On(0,now),r=data.On(1,now),m=data.On(2,now),scroll=data.wheelUntil>now;
        Round(g,-43,-52,86,118,38,A(0x35253c,46));
        Round(g,-40,-59,80,119,38,ink,ink,3);
        Round(g,-39,-59,78,115,37,light,ink,2.5f);
        Round(g,-33,-52,66,65,27,tint);
        using(GraphicsPath p=Box(-34,-53,68,65,28)){
            var c=g.Save();g.SetClip(p);
            if(l)using(var b=new SolidBrush(pop))g.FillRectangle(b,-35,-54,35,68);
            if(r)using(var b=new SolidBrush(pop))g.FillRectangle(b,0,-54,35,68);
            g.Restore(c);
        }
        Bar(g,0,-56,0,10,ink,2.4f);
        Bar(g,-35,3,35,3,ink,2.4f);
        Round(g,-7,-37,14,28,7,m||scroll?pop:light,ink,2.3f);
        for(int i=0;i<3;i++)Bar(g,-3,-28+i*5,3,-28+i*5,m||scroll?Color.White:ink,1.35f);
        if(l||r||m||scroll){
            string symbol=scroll?(data.side==1?(data.wheel>0?"→":"←"):(data.wheel>0?"↑":"↓")):(l&&r?"L+R":l?"L":r?"R":"M");
            Text(g,symbol,19,-25,8,50,39,pop);
        }else{Dot(g,0,29,6.3f,tint);Dot(g,-10,22,3.2f,tint);Dot(g,0,17,3.5f,tint);Dot(g,10,22,3.2f,tint);}
        for(int i=0;i<2;i++)Round(g,-43,-8+i*21,7,17,3,data.On(3+i,now)?pop:tint,ink,1.6f);
        g.Restore(st);
    }
    void Arm(Graphics g,bool right,float x,float y,float press){
        if(skins[second?1:0]!=null){
            var frame=g.Save();g.TranslateTransform(x,y+press*3);
            g.RotateTransform(right?15:-15);g.ScaleTransform(1+press*.05f,1-press*.11f);
            Color border=C(second?0x542113:0x4b160c), coat=C(second?0xde896a:0xfffcf7);
            Round(g,-18,-13,36,26,12,coat,border,2.8f);
            Bar(g,4,5,7,3,A(second?0x8d4733:0xe1979d,148),1.35f);
            Bar(g,9,7,12,4,A(second?0x8d4733:0xe1979d,148),1.35f);
            g.Restore(frame);return;
        }
        float h=right?350:181;
        float y0=193;
        float t=Math.Min(1,Math.Abs(x-h)/120);
        float e=right?1:-1;
        using(var shape=new GraphicsPath()){
            shape.AddBezier(h,y0,h+e*22,y0-2-t*19,x-e*25,y-5-t*15,x,y);
            using(Pen p=new Pen(C(second?0x613d35:0x382c34),40)){p.StartCap=p.EndCap=LineCap.Round;g.DrawPath(p,shape);}
            using(Pen p=new Pen(C(second?0xf3c29c:0xfffcf5),33)){p.StartCap=p.EndCap=LineCap.Round;g.DrawPath(p,shape);}
        }
        Character.Paw(g,second,right,x,y,right?9:-9,press);
    }
    void Button(Graphics g,RectangleF b,string text,bool dark){
        Round(g,b.X,b.Y+3,b.Width,b.Height,18,A(0x321b3e,50));
        Round(g,b.X,b.Y,b.Width,b.Height,18,dark?ink:light,ink,2.6f);
        Text(g,text,16,b.X+2,b.Y-1,b.Width-4,b.Height+1,dark?light:ink);
    }
    // From the front, the pet's right hand is on the viewer's left.
    static bool ScreenLeft(Cap c) {
        int k=c.scan;
        if(k==57)return false; // thumb
        if((k>=2&&k<=6)||(k>=16&&k<=20)||(k>=30&&k<=34)||(k>=44&&k<=48))return false;
        if(k==1||k==41||k==15||k==58||k==42||k==29||k==347||k==56||(k>=59&&k<=63))return false;
        return true;
    }
    static bool Prefer(Cap a,Cap b) {
        if(b==null)return true;
        int ap=(a.down?2:0)+(a.mod?0:1), bp=(b.down?2:0)+(b.mod?0:1);
        return ap>bp||(ap==bp&&a.contact>=b.contact);
    }
    public static void TypingPaws(Live data,long now,out Cap screenLeft,out Cap screenRight,out int count,out int held) {
        screenLeft=null;screenRight=null;count=0;held=0;
        foreach(Cap c in data.caps) if(c.Lit(now)){
            count++;if(c.down)held++;
            if(ScreenLeft(c)){if(Prefer(c,screenLeft))screenLeft=c;}
            else if(Prefer(c,screenRight))screenRight=c;
        }
    }

    public void Render(Graphics g,int width,int height,long now){
        g.Clear(Color.Transparent);
        float scale=width/(float)W;
        var saved=g.Save();Setup(g,scale);
        float t=now/1000f;
        bool blink=(now%4600<105&&now>1000)||(now%11800>11420&&now%11800<11530);
        Cap a,b;int count,held;bool active=data.Any(now);TypingPaws(data,now,out a,out b,out count,out held);
        float activity=active?.34f:0;
        if(data.actionUntil>now)activity=(float)Math.Min(1,(data.actionUntil-now)/175.0);
        Bitmap skin=skins[second?1:0];
        if(skin==null)Character.Draw(g,second,t,gazeX,gazeY,activity,blink);
        else {
            float k=Math.Min(285f/skin.Width,212f/skin.Height),w=skin.Width*k,h=skin.Height*k;
            g.DrawImage(skin,265-w/2+gazeX*3,221-h+(float)Math.Sin(t*2.6)*2-activity*5,w,h);
        }
        Base(g,width,height,scale);Underlight(g);KeyLights(g,now);
        float mx=560+data.velocityX*.33f+gazeX*2, my=286+data.velocityY*.22f+gazeY*2;
        Mouse(g,now,mx,my);
        bool typing=a!=null||b!=null;
        bool mouseDown=false;for(int i=0;i<5;i++)mouseDown|=data.On(i,now);
        bool mousePaw=!typing&&(data.mouseUntil>now||data.wheelUntil>now||mouseDown);
        float lpress=a==null?0:a.pressure(now),rpress=b==null?(mousePaw&&mouseDown?1:0):b.pressure(now);
        PointF ac=KeyCenter(a??data.At(36));  // J is the other paw's home key
        PointF bc=KeyCenter(b??data.At(33));  // F is this paw's home key
        float ax=a!=null?ac.X:typing?ac.X:164;
        float ay=a!=null?ac.Y-12:typing?ac.Y-25:210+(float)Math.Sin(t*2.7f)*2;
        float bx=b!=null?bc.X:mousePaw?mx+(data.On(0,now)?-13:data.On(1,now)?13:0):typing?bc.X:365;
        float by=b!=null?bc.Y-12:mousePaw?my-63:typing?bc.Y-25:210+(float)Math.Sin(t*2.7f+.7f)*2;
        // Place both paws even for a one-sided keystroke; repaint only actual lit caps.
        Arm(g,false,ax,ay,lpress);Arm(g,true,bx,by,rpress);
        if(!quiet)foreach(Cap c in data.caps)if(c.Lit(now))ProjectedCap(g,c,true);
        if(!quiet && count>0){
            string caption="";int used=0;
            for(int i=0;i<2;i++)foreach(Cap c in data.caps)if((held>0?c.down:c.Lit(now)) && c.mod==(i==0)&&used<4) {
                if(used>0)caption+=" + ";caption+=c.name;used++;
            }
            if((held>0?held:count)>used)caption+=" …";
            float size=caption.Length>23?12:caption.Length>15?14:caption.Length>9?17:21;
            float w=Math.Min(201,Math.Max(68,g.MeasureString(caption,FontFor(size)).Width+25));
            Round(g,502-w/2,111,w,47,17,ink,light,2.7f);
            Text(g,caption,size,502-w/2,110,w,48,Color.White);
        }
        if(!data.enabled || hover){

            Button(g,Switch,second?"布布  ⇄  一二":"一二  ⇄  布布",false);
            Button(g,Menu,"···",false);
        }
        g.Restore(saved);
    }
}

