using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using System.Runtime.InteropServices;

static class Checks {
    static void Check(bool cond,string check){if(!cond)throw new Exception(check);}
    static void Packet(){
        foreach(int h in new int[]{16,24}){
            Live live=new Live{enabled=true};IntPtr p=Marshal.AllocHGlobal(80);
            try{
                byte[] blank=new byte[80];Marshal.Copy(blank,0,p,80);
                Marshal.WriteInt32(p,1);Marshal.WriteInt16(p,h,29);Marshal.WriteInt16(p,h+6,17);
                Devices.Decode(p,(uint)h+16,h,live,1);Check(live.At(29).down,"raw Ctrl");
                Marshal.WriteInt16(p,h,54);Marshal.WriteInt16(p,h+6,16);
                Devices.Decode(p,(uint)h+16,h,live,2);Check(live.At(54).down&&!live.At(42).down,"raw RShift");
                Marshal.WriteInt16(p,h,30);Marshal.WriteInt16(p,h+6,65);
                Devices.Decode(p,(uint)h+16,h,live,3);Check(live.At(29).down&&live.At(54).down&&live.At(30).down,"raw chord");
                Marshal.WriteInt16(p,h+2,1);Devices.Decode(p,(uint)h+16,h,live,4);
                Check(!live.At(30).down&&live.At(30).Lit(5)&&!live.At(30).Lit(220),"raw release");
                Marshal.Copy(blank,0,p,80);Marshal.WriteInt16(p,h+4,0x401);
                Marshal.WriteInt16(p,h+6,-120);Marshal.WriteInt32(p,h+12,16);
                Devices.Decode(p,(uint)h+24,h,live,7);
                Check(live.On(0,7)&&live.wheel==-1&&live.velocityX>0,"raw mouse");
                live.Clear();Check(!live.Any(10),"cleanup");
            }finally{Marshal.FreeHGlobal(p);}
        }
    }
    static void State(){
        Live l=new Live(); Check(l.caps.Count==104,"104 caps");
        var farL=Canvas.ProjectKeyPoint(13,209);var farR=Canvas.ProjectKeyPoint(503,209);var nearL=Canvas.ProjectKeyPoint(13,346);var nearR=Canvas.ProjectKeyPoint(503,346);Check(farL.Y==farR.Y && nearL.Y==nearR.Y && nearR.X-nearL.X>farR.X-farL.X,"level horizontal edges / near wider");Check(Canvas.ProjectKeyPoint(l.At(57).X,l.At(57).Y).Y<Canvas.ProjectKeyPoint(l.At(1).X,l.At(1).Y).Y,"perspective key anchors");
        Check(l.At(57).Y < l.At(30).Y && l.At(30).Y < l.At(1).Y,"pet-facing rows");
        Check(l.At(82).X < l.At(57).X && l.At(30).X > l.At(38).X,"pet-facing columns");
        Check(Canvas.ProjectKeyPoint(503,346,0).Y < Canvas.ProjectKeyPoint(503,346,1).Y && Canvas.ProjectKeyPoint(503,346,1).Y < Canvas.ProjectKeyPoint(503,346,2).Y,"pitch depth order"); for(int i=0;i<3;i++)Check(Canvas.ProjectKeyPoint(13,346,i).Y==Canvas.ProjectKeyPoint(503,346,i).Y,"horizontal pitch axis");
        l.Key(30,0,65,0); Check(!l.At(30).down,"paused");
        l.enabled=true;
        foreach(Cap c in l.caps){
            int id=c.scan, scan=id&255, f=(id&256)!=0?2:0;
            int vk=id==512?19:id==311?44:id==69?144:1;
            l.Key(scan,f,vk,1000);Check(c.Lit(1001),c.name);
            foreach(Cap o in l.caps)if(c!=o)Check(!o.Lit(1001),"collision "+c.name);
            l.Key(scan,f|1,vk,1100);Check(!c.down&&!c.Lit(1500),"release "+c.name);
            l.Clear();
        }
        l.Key(28,0,13,20);l.Key(28,2,13,22);Check(l.At(28).down&&l.At(284).down,"two enters");
        l.Key(42,0,16,30);l.Key(54,0,16,32);Check(l.At(42).down&&l.At(54).down,"two shifts");
        l.Key(29,0,17,34);l.Key(29,2,17,35);Check(l.At(285).down&&l.At(29).down,"two ctrls");
        l.Key(56,0,18,36);l.Key(56,2,18,37);Check(l.At(312).down&&l.At(56).down,"two alts");
        for(int i=0;i<5;i++){
            l.Motion(1<<(i*2),0,0,0,false,40); Check(l.buttons[i],"mouse down");
            l.Motion(2<<(i*2),0,0,0,false,60); Check(!l.buttons[i]&&!l.On(i,200),"mouse up");
        }
        l.Motion(0x400,120,10,-10,false,70);Check(l.wheel==1&&l.side==0&&l.velocityY<0,"wheel");
        l.Motion(0x800,-120,0,0,false,80);Check(l.wheel==-1&&l.side==1,"hwheel");
        l.Clear();l.Motion(0,0,9000,1000,true,100);l.Motion(0,0,8000,2000,true,110);Check(l.velocityX<0&&l.velocityY>0,"absolute");
        l.Clear();Check(!l.Any(110),"clear all");
        Cap left,right;int n,held;
        l.Key(30,0,65,100);l.Motion(0,0,12,5,false,101);
        Canvas.TypingPaws(l,102,out left,out right,out n,out held);
        Check(left==null && right==l.At(30) && n==1 && held==1,"A uses one paw / other rests");
        l.Key(36,0,74,105);
        Canvas.TypingPaws(l,106,out left,out right,out n,out held);
        Check(left==l.At(36) && right==l.At(30) && held==2,"two simultaneous paw targets");
        l.Key(42,0,16,108);
        Canvas.TypingPaws(l,110,out left,out right,out n,out held);
        Check(left==l.At(36)&&right==l.At(30)&&held==3,"modifier does not steal paw");
        l.Key(30,1,65,111);l.Key(36,1,74,112);l.Key(42,1,16,113);
        Canvas.TypingPaws(l,300,out left,out right,out n,out held);
        Check(left==null&&right==null&&held==0,"both paws return after release");

    }
    public static int Run(){
        int step=1;
        try{
            Check(PetWindow.ShouldLink(true,false,false,false,false,false),"auto on");Check(!PetWindow.ShouldLink(true,false,false,true,false,false)&&!PetWindow.ShouldLink(true,true,false,false,false,false)&&!PetWindow.ShouldLink(true,false,false,false,false,true),"lock, exit and test off");
            State();step=2; Packet();step=3;
            using(Canvas art=new Canvas(new Live()))
            using(Bitmap b=new Bitmap(620,364,PixelFormat.Format32bppPArgb))
            using(Graphics g=Graphics.FromImage(b)){
                art.Render(g,620,364,120);Check(b.GetPixel(0,0).A==0&&b.GetPixel(265,100).A>20,"transparency");
                var edge=Canvas.ProjectKeyPoint(260,346,art.Pitch);int gx=(int)edge.X,gy=(int)edge.Y+12;
                var lamp=b.GetPixel(gx,gy);art.lights=false;art.Render(g,620,364,120);
                Check(b.GetPixel(gx,gy).ToArgb()!=lamp.ToArgb(),"backlight on/off pixel change");
                art.lights=true;
                art.second=true;art.data.enabled=true;art.data.Key(30,0,65,50);art.Render(g,620,364,120);
            }
            step=4;using(PetWindow form=new PetWindow(true)){
                Application.Run(form);Check(form.Verified,"native");
            }
            return 0;
        }catch(Exception){return step;}
    }
}
