using System;
using System.Drawing;
using System.Drawing.Drawing2D;

public static class Character {
 static Color C(int v) { return Color.FromArgb((int)(0xff000000u | (uint)v)); }
 static void E(Graphics g,float x,float y,float w,float h,Color fill,Color? stroke=null,float line=3) {
  using(var b=new SolidBrush(fill)) g.FillEllipse(b,x,y,w,h);
  if(stroke.HasValue) using(var p=new Pen(stroke.Value,line)) g.DrawEllipse(p,x,y,w,h);
 }
 static void Plush(Graphics g,GraphicsPath path,RectangleF box,Color top,Color bottom,Color line,float width) {
  using(var b=new LinearGradientBrush(box,top,bottom,LinearGradientMode.Vertical)) g.FillPath(b,path);
  using(var p=new Pen(line,width)) { p.LineJoin=LineJoin.Round; g.DrawPath(p,path); }
 }
 static void Curve(Graphics g,Color color,float width,float x1,float y1,float x2,float y2,float x3,float y3,float x4,float y4) {
  using(var p=new Pen(color,width)) {p.StartCap=LineCap.Round; p.EndCap=LineCap.Round; g.DrawBezier(p,x1,y1,x2,y2,x3,y3,x4,y4); }
 }
 static void Shape(Graphics g, Color fill, params PointF[] points) {using(var b=new SolidBrush(fill)) g.FillPolygon(b,points);}
 static void Heart(Graphics g,float x,float y,float s,Color fill) {
  using(var q=new GraphicsPath()) {q.AddBezier(x,y+s*.24f,x-s*.58f,y-s*.29f,x-s*.93f,y+s*.39f,x,y+s*.93f);q.AddBezier(x,y+s*.93f,x+s*.93f,y+s*.39f,x+s*.58f,y-s*.29f,x,y+s*.24f);q.CloseFigure();using(var b=new SolidBrush(fill))g.FillPath(b,q);}
 }
 static void Star(Graphics g,float x,float y,float s,Color fill) {
  Shape(g,fill,new PointF(x,y-s),new PointF(x+s*.24f,y-s*.24f),new PointF(x+s,y),new PointF(x+s*.24f,y+s*.24f),new PointF(x,y+s),new PointF(x-s*.24f,y+s*.24f),new PointF(x-s,y),new PointF(x-s*.24f,y-s*.24f));
 }
 public static void Draw(Graphics g,bool second,float t,float gazeX,float gazeY,float activity,bool blink) {
  Color outline=C(second?0x613d35:0x382c34);
  Color ear=C(second?0xd19675:0x483943);
  Color top=C(second?0xf3c29c:0xfffcf5);
  Color bottom=C(second?0xdca17e:0xeee3e9);
  Color accent=C(second?0xf3aa80:0xed91ac);
  var old=g.Save();
  g.TranslateTransform(265,124+(float)Math.Sin(t*2.3f)*2.7f-activity*1.8f);
  E(g,-132,73,267,22,Color.FromArgb(43,71,43,56));
  using(var q=new GraphicsPath()) {
   q.AddBezier(-124,89,-120,47,-99,28,-63,23); q.AddBezier(-63,23,-20,16,40,15,65,23);
   q.AddBezier(65,23,108,34,129,51,129,86); q.AddBezier(129,86,102,110,-104,111,-124,89); q.CloseFigure();
   Plush(g,q,new RectangleF(-126,13,256,100),top,bottom,outline,4.2f);
  }
  float nx=gazeX*3.8f, ny=gazeY*2.5f;
  g.TranslateTransform(nx,ny);
  E(g,-118,-109,62,59,ear,outline,4);
  E(g,56,-109,62,59,ear,outline,4);
  E(g,-105,-98,35,34,C(second?0xf7bf9c:0x63515d));
  E(g,70,-98,35,34,C(second?0xf7bf9c:0x63515d));
  using(var q=new GraphicsPath()) {
   q.AddBezier(-123,-15,-124,-65,-81,-101,-7,-100);q.AddBezier(-7,-100,73,-103,121,-73,123,-16);
   q.AddBezier(123,-16,128,38,86,65,0,65);q.AddBezier(0,65,-86,66,-127,38,-123,-15);q.CloseFigure();
   Plush(g,q,new RectangleF(-129,-105,258,174),top,bottom,outline,4.5f);
  }
  if(second) {
   Curve(g,C(0x716483),6,-106,-45,-112,-117,108,-119,106,-45);
   E(g,-121,-59,27,45,C(0xbeb1e4),C(0x675674),3);
   E(g,94,-59,27,45,C(0xbeb1e4),C(0x675674),3);
   E(g,-45,4,90,45,C(0xffddbd));
   Curve(g,C(0xffe4c5),2.2f,-20,-84,-7,-87,15,-88,33,-83);
  } else {
   Curve(g,C(0x53705f),2.8f,28,-97,33,-106,39,-111,46,-114);
   using(var leaf=new GraphicsPath()) {
    leaf.AddBezier(37,-106,39,-123,53,-123,62,-122); leaf.AddBezier(62,-122,60,-110,48,-103,37,-106); leaf.CloseFigure();
    Plush(g,leaf,new RectangleF(36,-124,28,24),C(0xa9d7a5),C(0x72a88b),C(0x53705f),1.8f);
   }
   Curve(g,C(0xffffff),3.8f,-41,-85,-23,-92,13,-94,37,-88);
  }
  float ex=gazeX*3, ey=gazeY*2.6f;
  Color eyes=C(second?0x4e3029:0x382d35);
  for(int s=-1;s<=1;s+=2) {
   float x=s*48;
   E(g,s*82-16,13,32,17,Color.FromArgb(150,accent));
   if(!second && !blink) E(g,x-19,-26,38,35,C(0x493b46));
   if(blink) Curve(g,eyes,3.8f,x-11,-9,x-6,-1,x+6,-1,x+11,-9);
   else {
    E(g,x-10+ex,-21+ey,20,25,eyes);
    E(g,x-6+ex,-17+ey,5.5f,5.5f,C(0xfffff7));
    E(g,x+2+ex,-6+ey,2.6f,2.6f,Color.FromArgb(180,C(0xffdfcc)));
   }
   var blushInk=Color.FromArgb(95,C(second?0xdc7290:0xe66685));
   Curve(g,blushInk,1.6f,s*82-5,21,s*82-5,19,s*82-3,17,s*82-3,17);
   Curve(g,blushInk,1.6f,s*82+2,22,s*82+2,20,s*82+4,18,s*82+4,18);
  }
  E(g,-7,7,14,9,eyes);
  if(activity>.03f) {
   E(g,-7,24,14,9+activity*4,eyes);
   E(g,-3,30+activity*2,6,4,C(0xfa9a9f));
  } else {
   Curve(g,eyes,2.7f,-11,23,-8,28,-4,29,0,24);
   Curve(g,eyes,2.7f,0,24,4,29,8,28,11,23);
  }
  g.TranslateTransform(-nx,-ny);
  if(!second) {
   using(var q=new GraphicsPath()) {
    q.AddBezier(-3,76,-34,57,-39,64,-33,89); q.AddBezier(-33,89,-31,102,-13,91,-3,84);
    q.AddBezier(-3,84,15,96,32,100,34,87); q.AddBezier(34,87,42,59,27,59,-3,76); q.CloseFigure();
    Plush(g,q,new RectangleF(-42,58,85,47),C(0x74616e),C(0x493943),outline,2.5f);
   }
   E(g,-8,74,16,16,C(0x9b7687),outline,2);
  } else {
   Curve(g,C(0x7f5250),3,-28,70,-17,76,7,77,23,67);
   Heart(g,24,74,13,C(0xf28a95));
  }
  if(activity>.05f) {
   var op=(int)(90+145*activity);
   Star(g,-137,8-(float)Math.Sin(t*8)*5,7,Color.FromArgb(op,C(0xf2ad6b)));
   Star(g,141,-43+(float)Math.Sin(t*6)*4,9,Color.FromArgb(op,accent));
  }
  g.Restore(old);
 }
 public static void Paw(Graphics g,bool second,bool right,float x,float y,float angleDegrees,float press) {
  var st=g.Save();
  g.TranslateTransform(x,y+press*3.4f);
  g.RotateTransform(angleDegrees);
  g.ScaleTransform(1+press*.06f,1-press*.09f);
  E(g,-23,5,51,20,Color.FromArgb(45,58,32,48));
  using(var q=new GraphicsPath()) {
   q.AddBezier(-27,-1,-28,-14,-20,-23,-4,-23);q.AddBezier(-4,-23,11,-24,25,-16,27,-7);
   q.AddBezier(27,-7,31,4,25,15,10,18);q.AddBezier(10,18,-9,24,-24,14,-27,-1);q.CloseFigure();
   Plush(g,q,new RectangleF(-29,-24,60,50),C(second?0xf7cdaa:0xfffaf6),C(second?0xdfa785:0xf0e1e9),C(second?0x613d35:0x382c34),3);
  }
  float f=right?1:-1;
  var toe=Color.FromArgb(155,C(second?0x9d6356:0xa67c8c));
  Curve(g,toe,1.7f,f*9,6,f*11,5,f*12,3,f*13,1);
  Curve(g,toe,1.7f,f*15,9,f*17,7,f*18,5,f*18,3);
  g.Restore(st);
 }
}
