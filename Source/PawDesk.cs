using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Threading;

sealed class Layer : IDisposable {
    [StructLayout(LayoutKind.Sequential)] struct Info {
        public int size,width,height;public ushort planes,bits;
        public uint compression, image;public int dpiX,dpiY;public uint used,important;
    }
    [StructLayout(LayoutKind.Sequential,Pack=1)] struct Blend {public byte op,flags,alpha,format;}
    [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr win,IntPtr dest,ref Point pos,ref Size size,IntPtr src,ref Point source,uint key,ref Blend blend,uint flags);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr bitmap);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr hdc,ref Info bi,uint usage,out IntPtr bits,IntPtr section,uint off);
    IntPtr dc,bmp,old;Bitmap bitmap;Graphics g;Size size;
    public Layer(Size s){
        size=s;dc=CreateCompatibleDC(IntPtr.Zero);
        Info info=new Info{size=40,width=s.Width,height=-s.Height,planes=1,bits=32};
        IntPtr data;bmp=CreateDIBSection(dc,ref info,0,out data,IntPtr.Zero,0);
        if(dc==IntPtr.Zero||bmp==IntPtr.Zero||data==IntPtr.Zero)throw new Win32Exception();
        old=SelectObject(dc,bmp);
        bitmap=new Bitmap(s.Width,s.Height,s.Width*4,PixelFormat.Format32bppPArgb,data);
        g=Graphics.FromImage(bitmap);
    }
    public void Show(IntPtr win,Point pos,Canvas art,long t){
        art.Render(g,size.Width,size.Height,t);g.Flush();
        Point source=Point.Empty;
        Blend b=new Blend{alpha=255,format=1};
        if(!UpdateLayeredWindow(win,IntPtr.Zero,ref pos,ref size,dc,ref source,0,ref b,2))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }
    public void Dispose(){g.Dispose();bitmap.Dispose();SelectObject(dc,old);DeleteObject(bmp);DeleteDC(dc);}
}
sealed class PetWindow:Form {
    readonly Live live=new Live();
    readonly Devices input=new Devices();
    readonly Canvas art;
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly ContextMenuStrip menu=new ContextMenuStrip();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly bool verify;
    Layer layer;
    bool dragging,closed,dialog,away,suspended;
    Point drag,origin;
    const int MinWidth=250, DefaultWidth=300, MaxWidth=350;
    static readonly int[] WidthOptions={250,300,350};
    int target=DefaultWidth;
    
    public bool Verified;
    public PetWindow(bool testing){
        verify=testing;art=new Canvas(live);
        TryDefaultSkin(0,"Yier.png");TryDefaultSkin(1,"Bubu.png");
        Text="一二布布 · PawDesk";ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;
        AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.Manual;TopMost=true;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        tray.Icon=Icon;tray.Text="一二布布 · 实时联动";tray.ContextMenuStrip=menu;
        tray.MouseClick+=delegate(object sender,MouseEventArgs e){
            if(e.Button==MouseButtons.Left){if(!Visible)Show();Recenter();SyncLink();}
        };
        menu.Opening+=delegate(object s,CancelEventArgs e){FillMenu();};
        
        tray.Visible=!testing;
        timer.Tick+=delegate { Tick(); };
        MouseDown+=Down;
        MouseMove+=delegate(object sender,MouseEventArgs e) {
            if(!dragging)return;
            Point point=Cursor.Position;
            Location=new Point(origin.X+point.X-drag.X,origin.Y+point.Y-drag.Y);
        };
        MouseUp+=delegate(object s,MouseEventArgs e){
            if(!dragging)return; dragging=false;Capture=false;Fit();
        };
        MouseCaptureChanged+=delegate{if(!Capture)dragging=false;};
        ResizeTo(target);Recenter();
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x80000|0x80|0x08000000;return p;}}
    protected override void OnPaintBackground(PaintEventArgs e){}
    protected override void OnPaint(PaintEventArgs e){}
    protected override void OnShown(EventArgs e){
        base.OnShown(e);if(!SyncLink()&&!verify)MessageBox.Show("Windows 未能开启实时联动，请退出后重新打开桌宠。","一二布布");Tick();timer.Start();
        if(verify) BeginInvoke((MethodInvoker)delegate{
            // Exercise the actual window without enabling real keyboard input.
            bool startsCompact=target==DefaultWidth&&Width<=DefaultWidth&&art.Pitch==0;
            Flip();ResizeTo(900);Tick();bool capsWidth=target==MaxWidth&&Width<=MaxWidth;
            Flip();ResizeTo(250);Tick();FillMenu();
            ToolStripMenuItem sizeMenu=null;
            bool noToggle=true;foreach(ToolStripItem m in menu.Items){if(m.Text=="桌宠大小")sizeMenu=m as ToolStripMenuItem;noToggle&=!m.Text.Contains("暂停")&&!m.Text.Contains("开启键鼠联动");}
            bool menuFits=sizeMenu!=null&&sizeMenu.DropDownItems.Count==3
                &&sizeMenu.DropDownItems[0].Text=="250 px"
                &&sizeMenu.DropDownItems[1].Text=="300 px"
                &&sizeMenu.DropDownItems[2].Text=="350 px";
            bool restore=true;
            for(int id=0;id<2;id++){
                art.second=id==1;art.SetSkin(id,null);Tick();
                RestoreDefaultSkin();Tick();restore&=art.skins[id]!=null;
            }
            Verified=noToggle&&startsCompact&&capsWidth&&target==MinWidth&&Width<=MinWidth&&menuFits&&restore&&IsHandleCreated&&Visible&&menu.Items.Count>=6;
            Close();
        });
    }
    void ResizeTo(int size){
        target=Math.Min(MaxWidth,Math.Max(MinWidth,size));
        int w=Math.Max(1,Math.Min(target,Screen.FromPoint(Cursor.Position).WorkingArea.Width-24));
        int h=(int)Math.Ceiling(w*Canvas.H/(double)Canvas.W);
        Point centre=new Point(Left+Width/2,Top+Height/2);
        if(layer!=null) layer.Dispose();
        Size=new Size(w,h);layer=new Layer(Size);
        Location=new Point(centre.X-w/2,centre.Y-h/2);Fit();
    }
    void Fit(){
        Rectangle rect=Screen.FromRectangle(Bounds).WorkingArea;
        Location=new Point(Math.Max(rect.Left,Math.Min(Left,rect.Right-Width)),Math.Max(rect.Top,Math.Min(Top,rect.Bottom-Height)));
    }
    void Recenter(){
        Rectangle r=Screen.FromPoint(Cursor.Position).WorkingArea;
        Location=new Point(r.Right-Width-24,r.Bottom-Height-24);Fit();
    }
    void Flip(){art.second=!art.second;Tick();}
    internal static bool ShouldLink(bool visible,bool closed,bool dialog,bool away,bool suspended,bool testing){
        return visible&&!closed&&!dialog&&!away&&!suspended&&!testing;
    }
    bool SyncLink(){
        bool want=ShouldLink(Visible,closed,dialog,away,suspended,verify);
        if(!want){Pause();return true;}
        if(live.enabled)return true;
        if(!IsHandleCreated||!input.Register(Handle,true))return false;
        live.enabled=true;tray.Text="一二布布 · 实时联动";
        return true;
    }
    void Pause(){
        if(live.enabled){live.enabled=false;if(IsHandleCreated)input.Register(Handle,false);}
        live.Clear();art.gazeX=art.gazeY=0;
    }

    void Down(object sender,MouseEventArgs e){
        if(e.Button==MouseButtons.Right){menu.Show(Cursor.Position);return;}
        if(e.Button!=MouseButtons.Left)return;
        float f=Canvas.W/(float)Width;
        PointF p=new PointF(f*e.X,f*e.Y);

        if(Canvas.Switch.Contains(p)){Flip();return;}
        if(Canvas.Menu.Contains(p)){menu.Show(Cursor.Position);return;}
        if(e.Clicks>=2){Flip();return;}
        dragging=true;Capture=true;drag=Cursor.Position;origin=Location;
    }
    void Tick(){
        if(closed||layer==null)return;
        long now=clock.ElapsedMilliseconds;
        Point pt=Cursor.Position;art.hover=Bounds.Contains(pt)||menu.Visible||dragging;
        bool hot=live.Any(now)||dragging;
        if(live.enabled && hot){
            Rectangle r=Screen.FromPoint(pt).Bounds;
            art.gazeX=(2f*(pt.X-r.Left)/r.Width)-1;art.gazeY=(2f*(pt.Y-r.Top)/r.Height)-1;
        }
        if(!hot){art.gazeX*=.9f;art.gazeY*=.9f;}
        live.velocityX*=.68f;live.velocityY*=.68f;
        timer.Interval=hot?16:art.hover?32:66;
        layer.Show(Handle,Location,art,now);
    }
    void Choice(ToolStripItemCollection items,string label,Action command,bool check=false){
        ToolStripMenuItem item=new ToolStripMenuItem(label);item.Checked=check;
        item.Click+=delegate{command();if(!closed)Tick();};items.Add(item);
    }
    void FillMenu(){
        while(menu.Items.Count>0)menu.Items[0].Dispose();
        var xs=menu.Items;

        Choice(xs,"一二  ·  叶子熊猫",delegate{art.second=false;},!art.second);
        Choice(xs,"布布  ·  耳机小熊",delegate{art.second=true;},art.second);
        xs.Add(new ToolStripSeparator());
        Choice(xs,"仅显示动作，不显示按键高亮与键名",delegate{art.quiet=!art.quiet;},art.quiet);
        var angles=new ToolStripMenuItem("键盘前后翻转");
        Choice(angles.DropDownItems,"更侧视 · 翻下",delegate{art.SetPitch(0);},art.Pitch==0);
        Choice(angles.DropDownItems,"中间角度",delegate{art.SetPitch(1);},art.Pitch==1);
        Choice(angles.DropDownItems,"更俯视 · 翻起",delegate{art.SetPitch(2);},art.Pitch==2);
        xs.Add(angles);
        Choice(xs,"键盘灯光",delegate{art.lights=!art.lights;},art.lights);

        var sizes=new ToolStripMenuItem("桌宠大小");
        foreach(int px in WidthOptions){
            int n=px; Choice(sizes.DropDownItems,n+" px",delegate{ResizeTo(n);},n==target);
        }
        xs.Add(sizes);
        Choice(xs,"总在最前",delegate{TopMost=!TopMost;},TopMost);
        Choice(xs,"移回屏幕右下角",Recenter);
        xs.Add(new ToolStripSeparator());
        Choice(xs,"为当前角色选择 PNG…",LoadSkin);
        Choice(xs,"恢复默认角色皮肤",RestoreDefaultSkin);
        Choice(xs,"使用简笔插画",delegate{art.SetSkin(art.second?1:0,null);},art.skins[art.second?1:0]==null);
        Choice(xs,"使用与隐私说明",Info);
        xs.Add(new ToolStripSeparator());
        Choice(xs,"退出桌宠",Close);
    }
    void Info(){
        dialog=true;SyncLink();
        try{
            MessageBox.Show("桌宠打开时自动跟随键鼠，退出桌宠即可停止。双击切换角色，拖动移动位置，右键打开菜单。\n\n联动只更新当前画面，不记录按键历史、不联网。旁人和录屏仍可看见当前按键，输入密码前请退出桌宠。锁屏时不接收输入，解锁后自动恢复。\n\n可为当前角色选择透明背景 PNG。","一二布布  ·  PawDesk",MessageBoxButtons.OK,MessageBoxIcon.Information);
        }finally{dialog=false;SyncLink();}
    }
    static Bitmap ReadPng(string path){
        var info=new FileInfo(path);
        if(info.Length>15*1024*1024)throw new InvalidDataException();
        using(FileStream f=File.OpenRead(path)){
            byte[] p=new byte[24];if(f.Read(p,0,p.Length)!=24||p[0]!=137||p[1]!=80||p[2]!=78||p[3]!=71)throw new InvalidDataException();
            for(int i=16;i<24;i+=4)if(p[i]!=0||p[i+1]!=0||p[i+2]*256+p[i+3]>4096)throw new InvalidDataException();
            f.Position=0;
            using(Image im=Image.FromStream(f,true,true)){
                if(im.RawFormat.Guid!=ImageFormat.Png.Guid)throw new InvalidDataException();
                return new Bitmap(im);
            }
        }
    }
    void RestoreDefaultSkin(){
        int id=art.second?1:0;
        TryDefaultSkin(id,id==1?"Bubu.png":"Yier.png");
    }
    void TryDefaultSkin(int id,string file){
        try{
            string path=Path.Combine(Application.StartupPath,"skins",file);
            if(File.Exists(path))art.SetSkin(id,ReadPng(path));
        }catch(Exception){/* Ignore malformed user-supplied artwork and keep the built-in illustration. */}
    }
    void LoadSkin(){
        dialog=true;SyncLink();
        try{
            using(var chooser=new OpenFileDialog{Filter="PNG 图片|*.png",Title="为当前角色选择正面透明 PNG",RestoreDirectory=true}){
                if(chooser.ShowDialog()!=DialogResult.OK)return;
                art.SetSkin(art.second?1:0,ReadPng(chooser.FileName));
            }
        }catch(Exception){MessageBox.Show("请选择有效的 PNG 文件（边长不超过 4096 像素、文件不超过 15 MB）。","一二布布");}
        finally{dialog=false;SyncLink();}
    }
    [DllImport("wtsapi32.dll")]static extern bool WTSRegisterSessionNotification(IntPtr h,uint flags);
    [DllImport("wtsapi32.dll")]static extern bool WTSUnRegisterSessionNotification(IntPtr h);
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);WTSRegisterSessionNotification(Handle,0);}
    protected override void OnHandleDestroyed(EventArgs e){
        if(live.enabled){live.enabled=false;input.Register(Handle,false);live.Clear();}
        WTSUnRegisterSessionNotification(Handle);base.OnHandleDestroyed(e);
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0xff&&live.enabled){
            long now=clock.ElapsedMilliseconds;
            input.Read(m.LParam,live,now);
            if(timer.Interval!=16)timer.Interval=16;
        }else if(m.Msg==0xFE && m.WParam.ToInt32()==2){ live.Clear(); }else if(m.Msg==0x2b1){
            int what=m.WParam.ToInt32();
            if(what==7||what==2||what==4){away=true;Pause();}
            else if(what==8||what==1||what==3){away=false;SyncLink();}
        }else if(m.Msg==0x218){int p=m.WParam.ToInt32();if(p==4){suspended=true;Pause();}else if(p==6||p==7||p==18){suspended=false;SyncLink();}}
        else if(m.Msg==0x7e && layer!=null&&!closed)Fit();
        base.WndProc(ref m);
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        closed=true;timer.Stop();Pause();tray.Visible=false;base.OnFormClosing(e);
    }
    protected override void Dispose(bool disposing){
        if(disposing&&!IsDisposed){closed=true;timer.Dispose();tray.Dispose();menu.Dispose();if(layer!=null)layer.Dispose();art.Dispose();input.Dispose();}
        base.Dispose(disposing);
    }
}

static class Program {
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [STAThread] static int Main(string[] args){
        SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        if(args.Length==1 && args[0]=="--self-test")return Checks.Run();
        bool first;
        using(var mutex=new Mutex(true,@"Local\PawDesk.52D8C45C",out first)){
            if(!first){MessageBox.Show("桌宠已启动，请右键点击任务栏通知区域的桌宠图标。","一二布布");return 0;}
            using(var form=new PetWindow(false))Application.Run(form);
        }
        return 0;
    }
}


