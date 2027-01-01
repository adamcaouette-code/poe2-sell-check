using System;

// Offline export only. Input and output are unpremultiplied BGRA, tightly packed.
// Each row describes the source disc (cx,cy,rx,ry), then visible rim arcs in
// clockwise degrees from twelve o'clock. Other sectors are behind the relief.
public static class HaloRaster {
  static readonly double[][] Guides = {
    new double[]{390,130,84,80, 0,110,206,360},       // wolf
    new double[]{1143,130,83,80, 0,110,224,360},     // serpent
    new double[]{391,446,78,75, 0,92,209,360},       // raven
    new double[]{1126,444,80,78, 0,49,64,83,209,360},// dragon
    new double[]{394,750,74,72, 0,82,277,360},       // phoenix
    new double[]{1142,758,83,80, 0,124,236,360},     // skull
    new double[]{391,139,96,92, 5,86,94,120,231,266,274,355}, // compass
    new double[]{1139,135,98,94, 0,147,217,360},    // charm
    new double[]{390,438,92,88, 0,132,228,360},     // life
    new double[]{1137,437,90,86, 6,145,215,354},    // mana
    new double[]{391,756,92,88, 0,119,241,360},    // jewel
    new double[]{1138,750,94,90, 0,122,238,360},   // relic
    new double[]{390,130,117,110, 51,69,291,360},         // tablet, central slab occludes most of the halo
    new double[]{1146,125,106,102, 0,40,94,153,244,360}, // key
    new double[]{391,435,98,94, 0,127,233,360},    // rune
    new double[]{1136,428,102,97, 0,33,217,360},   // essence
    new double[]{396,762,119,111, 5,28,42,57,73,86,96,112,127,139,222,232,249,262,279,288,302,318,334,354},
    new double[]{1140,748,104,100, 8,78,282,355}   // fragment
  };
  public static double[] Geometry(int i) {
    double[] a=Guides[i];
    int row=(i%6)/2;
    int edge=new int[]{225,541,857}[row];
    int top=(i<6 ? new int[]{44,359,673} : new int[]{13,326,636})[row];
    double yScale=70.0/(edge-top);
    double radius=a[3]*yScale;
    return new double[]{156,(a[1]-top)*yScale,radius,a[0],a[1],a[2],a[3],top,edge};
  }
  static byte Clamp(double n) {return (byte)Math.Min(255,Math.Max(0,n+0.5));}
  static bool Visible(double[] guide, double x, double y) {
    double deg=Math.Atan2(x,-y)*180/Math.PI;
    if(deg<0) deg+=360;
    for(int i=4;i<guide.Length;i+=2) if(deg>=guide[i] && deg<=guide[i+1]) return true;
    return false;
  }

  // Sample the full-resolution painting at 4x the nominal UI resolution.
  // Pin the halo to a square. Absorb any remaining width in the outer tracery.
  public static byte[] Bake(byte[] src,int atlasW,byte[] leaf,int leafW,int leafH,int id){
    double[] m=Geometry(id), a=Guides[id];
    double r=m[2],cx=m[0],cy=m[1], x0=id%2==0?34:783;
    double zone=r+Math.Min(11,r*0.3), core=zone*a[2]/r;
    int w=312*4,h=108*4;
    byte[] dst=new byte[w*h*4];
    for(int j=0;j<h;j++){
      double y=(j+0.5)/4, v=y-cy;
      bool label=y>=70;
      double sy=label?m[8]+(y-70)*96/38 : a[1]+v*a[3]/r;
      for(int i=64;i<w-64;i++){
        double x=(i+0.5)/4,u=x-cx;
        double sx;
        if(label) sx=x0+(x-16)*720/280;
        else if(u < -zone) sx=x0+(x-16)*(a[0]-core-x0)/(140-zone);
        else if(u > zone) sx=x0+720-(296-x)*(x0+720-a[0]-core)/(140-zone);
        else sx=a[0]+u*a[2]/r;
        // Sub-pixel texture lookup, interpolating only in premultiplied space.
        int xx=(int)(sx-0.5), yy=(int)(sy-0.5), p=(yy*atlasW+xx)*4, o=(j*w+i)*4;
        double fx=sx-0.5-xx,fy=sy-0.5-yy;
        double B=0,G=0,R=0,A=0;
        for(int t=0;t<4;t++){
          int k=p+(t%2)*4+(t/2)*atlasW*4;
          double alpha=(t%2==0?1-fx:fx)*(t<2?1-fy:fy)*src[k+3];
          B+=alpha*src[k];G+=alpha*src[k+1];R+=alpha*src[k+2];A+=alpha;
        }
        if(A>0) {B/=A;G/=A;R/=A;}
        // All outlines are portions of the same analytic circle, including
        // partial halos. No separate X and Y radii enter the distance test.
        if(!label && Math.Abs(u)<r+1.7) {
          double d=Math.Sqrt(u*u+v*v), q=r-d;
          if(q>-1.65 && q<2.6 && Visible(a,u,v)){
            if(q>=0 && q<2.25){
              int off=4*(((j*3+id*47)%leafH)*leafW+((i*3+id*83)%leafW));
              double light=0.84-0.25*v/r-0.08*u/r;
              if(q<0.30 || q>=1.96) light*=0.32;
              else if(q<0.64) light*=1.25;
              else if(q>1.5) light*=0.68;
              double metal=leaf[off+1]*0.77+leaf[off+2]*0.23;
              if(id==0) {R=metal*1.12;G=metal*1.06;B=metal*0.96;}
              else if(id==3) {R=metal*1.21;G=metal*0.78;B=metal*0.52;}
              else {R=metal*1.19;G=metal*0.98;B=metal*0.64;}
              R*=light;G*=light;B*=light;A=255;
            } else if(q<0 && v<-0.36*r && A<250) A=0;
            else if(q<0 && q>-0.55){R*=0.38;G*=0.38;B*=0.38;}
          }
        }
        if(A>5) {dst[o]=Clamp(B);dst[o+1]=Clamp(G);dst[o+2]=Clamp(R);dst[o+3]=Clamp(A);}
      }
    }
    return dst;
  }
}

