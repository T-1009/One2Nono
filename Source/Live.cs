using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;

// Physical US/ANSI key positions. No conversion to characters, text or history.
// Each cap has one transient down bit, transient highlight expiry and contact motion.
sealed class Cap {
    public int scan; public string legend, name;
    public RectangleF box; public bool mod, down, bright;
    public long until, contact;
    public float X { get { return box.X+box.Width/2; } }
    public float Y { get { return box.Y+box.Height/2; } }
    public bool Lit(long now) {return down || now<until;}
    public float pressure(long now) {
        long elapsed=now-contact;
        return !Lit(now)?0:elapsed<115 ? (float)(.72+.28*Math.Cos(elapsed*.048)) : .74f;
    }
}
sealed class Live {
    public readonly List<Cap> caps = new List<Cap>();
    readonly Dictionary<int,Cap> index = new Dictionary<int,Cap>();
    public bool[] buttons=new bool[5]; public long[] glow=new long[5];
    public long wheelUntil,mouseUntil,actionUntil;
    public int wheel, side; public float velocityX, velocityY; int absX, absY; bool lastAbs;
    public bool enabled=false;
    // All times are from a monotonic stopwatch; no wall clock or keystroke log.
    const float u=20.64f, y0=218, pitch=20.2f;
    public Live(){
        Add(1,"Esc",0,0,1,1,"Esc",true);
        for(int n=0;n<12;n++) Add(n<10?59+n:87+n-10,"F"+(n+1),2+n+.5f*(n/4),0,1,1,null,n>=4&&n<8);
        Row(0,1,2,"1 2 3 4 5 6 7 8 9 0 - =",false,1);
        Add(41,"ˋ",0,1,1,1,"\u0060");Add(14,"Bksp",13,1,2,1,"Backspace",true);
        Add(15,"Tab",0,2,1.5f,1,null,true);
        Row(1,1.5f,16,"Q W E R T Y U I O P [ ]");
        Add(43,"\\",13.5f,2,1.5f);
        Add(58,"Caps",0,3,1.75f,1,"Caps Lock",true);
        Row(2,1.75f,30,"A S D F G H J K L ; '");
        Add(28,"Enter",12.75f,3,2.25f,1,null,true);
        Add(42,"Shift",0,4,2.25f,1,"L Shift",true,true);
        Row(3,2.25f,44,"Z X C V B N M , . /");
        Add(54,"Shift",12.25f,4,2.75f,1,"R Shift",true,true);
        Add(29,"Ctrl",0,5,1.25f,1,"L Ctrl",true,true);
        Add(347,"Win",1.25f,5,1.25f,1,"L Win",true,true);
        Add(56,"Alt",2.5f,5,1.25f,1,"L Alt",true,true);
        Add(57,"",3.75f,5,6.25f,1,"Space");
        Add(312,"Alt",10,5,1.25f,1,"R Alt",true,true);
        Add(348,"Win",11.25f,5,1.25f,1,"R Win",true,true);
        Add(349,"▤",12.5f,5,1.25f,1,"Menu",true);
        Add(285,"Ctrl",13.75f,5,1.25f,1,"R Ctrl",true,true);
        float nav=15.36f,num=18.72f;
        Add(311,"Prt",nav,0,1,1,"PrtSc",true);Add(70,"Scr",nav+1,0,1,1,"Scroll Lock",true);
        Add(512,"Pau",nav+2,0,1,1,"Pause",true);
        Add(338,"Ins",nav,1,1,1,"Insert",true);Add(327,"Hm",nav+1,1,1,1,"Home",true);Add(329,"Pg↑",nav+2,1,1,1,"PgUp",true);
        Add(339,"Del",nav,2,1,1,"Delete",true);Add(335,"End",nav+1,2,1,1,null,true);Add(337,"Pg↓",nav+2,2,1,1,"PgDn",true);
        Add(328,"↑",nav+1,4,1,1,null,true);Add(331,"←",nav,5,1,1,null,true);Add(336,"↓",nav+1,5,1,1,null,true);Add(333,"→",nav+2,5,1,1,null,true);
        Add(69,"NL",num,1,1,1,"Num Lock",true);Add(309,"/",num+1,1,1,1,"Num /",true);Add(55,"*",num+2,1,1,1,"Num *",true);Add(74,"−",num+3,1,1,1,"Num −",true);
        for(int r=0;r<3;r++) for(int j=0;j<3;j++) Add(71+r*4+j,(7-r*3+j).ToString(),num+j,r+2,1,1,"Num "+(7-r*3+j));
        Add(78,"+",num+3,2,1,2,"Num +",true);
        Add(284,"↵",num+3,4,1,2,"Num Enter",true);
        Add(82,"0",num,5,2,1,"Num 0");Add(83,".",num+2,5,1,1,"Num .");
    }
    void Row(int r,float start,int id,string letters,bool accent=false,int unused=0) {
        foreach(string s in letters.Split(' ')) {Add(id++,s,start++,r+1,1,1,null,accent);}
    }
    void Add(int id,string legend,float x,float y,float w=1,float h=1,string name=null,bool accent=false,bool mod=false){
        Cap c=new Cap{scan=id,legend=legend,name=name??legend,mod=mod,bright=accent,box=new RectangleF(24+x*u,y0+y*pitch+(y==0?0:4.4f),w*u-2.05f,h*pitch-2.4f)};
        // Observer faces the pet: rotate physical key positions, not labels.
        c.box=new RectangleF(515.2f-c.box.Right,559.2f-c.box.Bottom,c.box.Width,c.box.Height);
        caps.Add(c);index.Add(id,c);
    }
    public Cap At(int scan) {Cap c;index.TryGetValue(scan,out c);return c;}
    public void Key(int make,int flags,int vk,long now) {
        if(!enabled || vk==255 || make==255)return;
        bool up=(flags&1)!=0;
        int code=(make&255)|((flags&2)!=0?256:0);
        if(vk==19 || vk==3) code=512;
        else if(vk==44) code=311;
        else if(vk==144) code=69;
        else if((flags&4)!=0)return;
        Cap c=At(code);if(c==null)return;
        c.down=!up && code!=512 && code!=311;
        if(!up) {
            c.contact=now; c.until=now+(code==512||code==311?155:82);
            actionUntil=now+220;
        }
    }
    public bool On(int i,long now){return buttons[i]||now<glow[i];}
    public void Motion(int flags,int delta,int x,int y,bool absolute,long now){
        if(!enabled)return;
        for(int i=0;i<5;i++){
            if((flags&(1<<(i*2)))!=0){buttons[i]=true;glow[i]=now+108;actionUntil=now+240;}
            if((flags&(2<<(i*2)))!=0)buttons[i]=false;
        }
        if((flags&0xc00)!=0){
            wheel=delta>=0?1:-1;side=(flags&0x800)!=0?1:0;wheelUntil=now+192;actionUntil=now+180;
        }
        if(absolute){int oldX=absX,oldY=absY;absX=x;absY=y;x=lastAbs?(absX-oldX)/30:0;y=lastAbs?(absY-oldY)/30:0;lastAbs=true;}else lastAbs=false; {velocityX=Math.Max(-30,Math.Min(30,velocityX+x*.45f));velocityY=Math.Max(-30,Math.Min(30,velocityY+y*.45f));}
        mouseUntil=now+200;
    }
    public void Clear(){
        foreach(Cap c in caps){c.down=false;c.until=c.contact=0;}
        Array.Clear(buttons,0,5);Array.Clear(glow,0,5);
        wheel=side=0;wheelUntil=mouseUntil=actionUntil=0;velocityX=velocityY=0;lastAbs=false;absX=absY=0;
    }
    public bool Any(long now){
        if(now<actionUntil||now<mouseUntil)return true;
        foreach(bool b in buttons)if(b) return true;
        foreach(Cap c in caps)if(c.Lit(now))return true;
        return false;
    }
}

// Register only while visible and enabled. No hooks, no interception, no injection.
// Windows delivers WM_INPUT to the top-level pet; the focused app retains normal input.
sealed class Devices : IDisposable {
    [StructLayout(LayoutKind.Sequential)] struct Device {
        public ushort page, usage; public uint flags;public IntPtr target;
    }
    [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterRawInputDevices([In] Device[] devices,uint n,uint size);
    [DllImport("user32.dll",SetLastError=true)] static extern uint GetRawInputData(IntPtr h,uint command,IntPtr data,ref uint size,uint headerSize);
    readonly uint header=(uint)(8+2*IntPtr.Size);
    IntPtr packet=Marshal.AllocHGlobal(96);
    public bool Register(IntPtr target,bool on){
        uint option=on?0x2100u:1u; IntPtr win=on?target:IntPtr.Zero;
        Device[] d={new Device{page=1,usage=6,flags=option,target=win},new Device{page=1,usage=2,flags=option,target=win}};
        return RegisterRawInputDevices(d,2,(uint)Marshal.SizeOf(typeof(Device)));
    }
    public void Read(IntPtr handle,Live state,long now){
        if(!state.enabled || packet==IntPtr.Zero)return;
        uint length=96;
        uint got=GetRawInputData(handle,0x10000003u,packet,ref length,header);
        if(got==uint.MaxValue || got<header+16)return;
        int offset=(int)header;
        Decode(packet,got,offset,state,now);
    }
    internal static void Decode(IntPtr packet,uint got,int offset,Live state,long now){
        uint header=(uint)offset;if(got<header+16 || got==uint.MaxValue || !state.enabled)return;
        if(Marshal.ReadInt32(packet)==1){
            state.Key((ushort)Marshal.ReadInt16(packet,offset),(ushort)Marshal.ReadInt16(packet,offset+2),(ushort)Marshal.ReadInt16(packet,offset+6),now);
        }else if(Marshal.ReadInt32(packet)==0 && got>=header+24){
            state.Motion((ushort)Marshal.ReadInt16(packet,offset+4), Marshal.ReadInt16(packet,offset+6),Marshal.ReadInt32(packet,offset+12),Marshal.ReadInt32(packet,offset+16),(Marshal.ReadInt16(packet,offset)&1)!=0,now);
        }
    }
    public void Dispose(){if(packet!=IntPtr.Zero){Marshal.FreeHGlobal(packet);packet=IntPtr.Zero;}}
}

