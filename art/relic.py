# Sculpts the bronze header as a height map, then lights and weathers it. All shapes are original.
import numpy as np, math
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import distance_transform_edt as edt, gaussian_filter as blur, zoom, sobel
S=4; W,H=390,122
rng=np.random.default_rng(11)
def noise(w,h,cell,oct=4,sx=1,sy=1):
    out=np.zeros((h,w)); amp=1; tot=0
    for o in range(oct):
        c=max(2,cell/2**o); gw,gh=int(w/(c*sx))+3,int(h/(c*sy))+3
        g=zoom(rng.random((gh,gw)),(h/(gh-2),w/(gw-2)),order=3)[:h,:w]; out+=amp*g; tot+=amp; amp*=.55
    return out/tot
def mask(fn):
    im=Image.new('L',(W*S,H*S),0); d=ImageDraw.Draw(im); fn(d); return np.asarray(im)>127
P=lambda pts:[(x*S,y*S) for x,y in pts]
def poly(pts): return mask(lambda d:d.polygon(P(pts),fill=255))
def circ(x,y,r): return mask(lambda d:d.ellipse([(x-r)*S,(y-r)*S,(x+r)*S,(y+r)*S],fill=255))
def ring(x,y,r,t): return circ(x,y,r)&~circ(x,y,r-t)
def line(pts,w): return mask(lambda d:d.line(P(pts),fill=255,width=int(w*S),joint='curve'))
def up(m,b): t=np.clip(edt(m)/(b*S),0,1); return np.sin(t*np.pi/2)
mx=lambda pts:[(W-x,y) for x,y in pts]
C=W/2
body=[(8,42),(30,42),(36,36),(128,36),(146,24),(244,24),(262,36),(354,36),(360,42),(382,42),(382,112),(374,118),(16,118),(8,112)]
h=np.zeros((H*S,W*S)); M=poly(body)
# sun rays behind the gem
rays=np.zeros_like(M)
for i in range(15):
    a=math.pi*(1.04+ .92*i/14); L=37 if i%2==0 else 29; w=.10
    rays|=poly([(C+18*math.cos(a-w*1.5),30+18*math.sin(a-w*1.5)),(C+L*math.cos(a)*1.12,31+L*math.sin(a)*.80),(C+18*math.cos(a+w*1.5),30+18*math.sin(a+w*1.5))])
halo=circ(C,30,20.5); M=M|rays|halo
h+=up(poly(body),5)*7
h=np.maximum(h,up(rays,2)*5)
rim=poly([(44,50),(346,50),(346,110),(44,110)]); plate=poly([(49,55),(341,55),(341,105),(49,105)])
h+=up(rim,2)*2.2; h-=up(plate,2.5)*5.2
# end blocks: raised tablets with a carved sunburst diamond
for f in(lambda p:p,mx):
    blk=poly(f([(13,50),(38,50),(38,110),(13,110)])); h+=up(blk,2.2)*2.2
    dm=poly(f([(25.5,58),(36,80),(25.5,102),(15,80)])); h-=up(dm,2)*4; h+=up(poly(f([(25.5,67),(31.5,80),(25.5,93),(19.5,80)])),3)*4.6
    for y in(54.5,105.5): h+=up(circ(*f([(17.2,y)])[0],2),1.8)*2; h+=up(circ(*f([(33.8,y)])[0],2),1.8)*2
    # engraved braid along the top edge
    for k in range(7):
        x=56+k*11; h-=up(line(f([(x,46.5),(x+5.5,40.5),(x+11,46.5)]),1.1),.8)*1.7; h-=up(line(f([(x,40.5),(x+5.5,46.5),(x+11,40.5)]),1.1),.8)*1.7
h=np.maximum(h,up(halo,3)*10); h-=up(ring(C,30,17.5,1.6),.9)*2.4; h-=up(circ(C,30,13),2)*6
for i in range(16):
    a=2*math.pi*i/16; h+=up(circ(C+19.2*math.cos(a),30+19.2*math.sin(a),1.1),1)*1.3
# wear: dents, pits, scratches
n1=noise(W*S,H*S,120,5); n2=noise(W*S,H*S,22,4); n3=noise(W*S,H*S,7,2)
pits=np.clip((noise(W*S,H*S,13,3)-.60)*9,0,1); h=blur(h,1.2)-pits*1.1*(n1>.45)+(n2-.5)*1.5+(n3-.5)*.55
for _ in range(38):
    x,y=rng.uniform(10,380),rng.uniform(36,116); a=rng.normal(.15,.5); L=rng.uniform(4,22)
    h-=blur(line([(x,y),(x+L*math.cos(a),y+L*math.sin(a))],.35).astype(float),.8)*.55
h*=S/4
gx,gy=sobel(h,1)/8,sobel(h,0)/8; k=1.15; nz=1/np.sqrt(1+(k*gx)**2+(k*gy)**2); nx,ny=-k*gx*nz,-k*gy*nz
l=np.array([-.42,-.68,.60]); l/=np.linalg.norm(l); dif=np.clip(nx*l[0]+ny*l[1]+nz*l[2],0,1)
hv=l+np.array([0,0,1]); hv/=np.linalg.norm(hv); sp=np.clip(nx*hv[0]+ny*hv[1]+nz*hv[2],0,1)
cav=np.clip((blur(h,9)-h)*.42,0,1); edge=np.clip((h-blur(h,5))*.75,0,1)
def mix(a,b,t): return a*(1-t[...,None])+np.array(b,float)*t[...,None]
col=np.ones((H*S,W*S,3))*np.array([112,78,40.]); col=mix(col,[70,46,24],np.clip((n1-.42)*3,0,1)*.8); col=mix(col,[138,100,52],np.clip((n2-.5)*3,0,1)*.45)
drip=noise(W*S,H*S,26,4,sx=.35,sy=3.2)
rust=np.clip((n1*.45+n2*.25+drip*.4-.545)*8,0,1)
rcol=np.stack([150+50*(n3-.5),70+40*(n3-.5),28+20*(n3-.5)],-1); col=col*(1-rust[...,None]*.78)+rcol*rust[...,None]*.78
ver=np.clip((noise(W*S,H*S,46,5)-.50)*7,0,1)*np.clip(cav*1.7+.18,0,1); col=mix(col,[82,128,108],ver*.62)
col=mix(col,[20,13,8],np.clip(cav*1.15,0,1)*.80); shiny=edge*(1-rust*.75)*np.clip((n2-.30)*3,0,1); col=mix(col,[214,170,98],np.clip(shiny,0,1)*.85)
yy,xx=np.mgrid[0:H*S,0:W*S]; u=(xx/S-C)/C; v=yy/S
occ=np.clip((blur(h,30)-h)*.09,0,.55)                       # wide soft shadow beside tall parts
cast=np.zeros_like(h)                                       # shadows thrown down and right by raised edges
for k in range(2,30,3):
    q=np.roll(np.roll(h,k,0),int(k*.6),1)-h-k*.42; cast=np.maximum(cast,np.clip(q*.16,0,1))
cast=blur(cast,2.5)
pool=.60+.42*np.exp(-((u/.62)**2)-((v-34)/62)**2)           # light falls around the gem and dies toward the ends
lit=col*((.19+1.42*dif**1.45)*pool*(1-occ)*(1-.62*cast))[...,None]+np.array([255,214,150.])*((sp**26)*(.07+.60*shiny)*(1-rust*.8)*pool)[...,None]
lit*=(1-.38*np.linspace(0,1,H*S)**1.5)[:,None,None]
pl=up(plate,3); lit*=(1-.45*pl)[...,None]
alpha=np.clip(blur(M.astype(float),1.0)*1.0,0,1)
img=Image.fromarray(np.dstack([np.clip(lit,0,255),alpha*255]).astype('uint8'),'RGBA')
def gem(c):
    r=11.5; g=Image.new('RGBA',(W*S,H*S)); a=np.zeros((H*S,W*S,4)); yy,xx=np.mgrid[0:H*S,0:W*S]; X=(xx/S-C)/r; Y=(yy/S-30)/r; d=np.sqrt(X*X+Y*Y); m=np.clip((1-d)*r*S/1.5,0,1)
    z=np.sqrt(np.clip(1-d*d,0,1)); L=np.clip(X*l[0]+Y*l[1]+z*l[2],0,1); base=np.array(c,float)
    inner=np.exp(-((X-.25)**2+(Y-.38)**2)*3.2); t=np.clip(.16+.42*L+.85*inner,0,1.3)[...,None]; v=base*t*np.array([1.06,1,1])**(1-t)*np.where(t<1,t**np.array([0,.55,.75]),1)+255*(np.exp(-((X+.36)**2+(Y+.46)**2)*26)*.9)[...,None]*np.ones(3)
    v*=(.82+.36*n2)[...,None]; a[...,:3]=np.clip(v,0,255); a[...,3]=m*255; return Image.fromarray(a.astype('uint8'),'RGBA')
def glow(c):
    yy,xx=np.mgrid[0:H*S,0:W*S]; d=np.hypot(xx/S-C,yy/S-30); a=np.zeros((H*S,W*S,4)); a[...,:3]=c; a[...,3]=np.clip(np.exp(-(d/17)**2)*70,0,255); return Image.fromarray(a.astype('uint8'),'RGBA')
if __name__=='__main__':
    F='../fonts/'; f=lambda n,s:ImageFont.truetype(F+n+'.ttf',int(s*2)); T=lambda s:f('AlegreyaSC_700Bold',s); B=lambda s:f('Barlow_400Regular',s); SB=lambda s:f('Barlow_600SemiBold',s)
    img.save('header_x4.png')
    def card(c,name,base,verd,sure,price,drop,lines,src):
        w,ht=430,470; im=Image.new('RGB',(w*2,ht*2),(30,28,26)); a=np.asarray(im).astype(float); 
        x0=20; bx0,bx1=x0+20,x0+370; top=20
        d=ImageDraw.Draw(im); by=top+112; n=len(lines); bot=by+162+n*25
        # bronze rails down the sides and along the bottom, cut from the same weathered metal
        tex=Image.fromarray(np.clip(lit,0,255).astype('uint8')).resize((W*2,H*2),Image.LANCZOS)
        seg=tex.crop((57*2,38*2,132*2,49*2)).resize((150,14),Image.LANCZOS); seg=seg.point(lambda q:min(255,int(q*.92))); rl=Image.new('RGB',(1050,14)); [rl.paste(seg if i%2==0 else seg.transpose(Image.FLIP_LEFT_RIGHT),(i*150,0)) for i in range(7)]
        d.rectangle([bx0*2,by*2-6,bx1*2,bot*2],fill=(12,10,8))
        v=rl.rotate(90,expand=True).crop((0,0,10,(bot-by)*2+6)); im.paste(v,(bx0*2,by*2-6)); im.paste(v.transpose(Image.FLIP_LEFT_RIGHT),(bx1*2-10,by*2-6)); im.paste(rl.crop((0,0,(bx1-bx0)*2,10)),(bx0*2,bot*2-10))
        a=np.asarray(im).astype(float).copy(); Y0,Y1=by*2-6,bot*2+1; t=np.arange(Y1-Y0)/2.
        f=(1-.75*np.exp(-t/11))*(1-.22*t/t[-1]); a[Y0:Y1,bx0*2:bx1*2+1]*=f[:,None,None]; im.paste(Image.fromarray(a.astype('uint8'))); d=ImageDraw.Draw(im)
        d.rectangle([bx0*2,by*2-6,bx1*2,bot*2],outline=tuple(int(q*.8) for q in c)); d.rectangle([bx0*2+11,by*2-6,bx1*2-11,bot*2-11],outline=(8,6,4))
        hd=Image.alpha_composite(Image.alpha_composite(img,glow(c)),gem(c)).resize((W*2,H*2),Image.LANCZOS)
        al=Image.new('L',(hd.width+120,hd.height+120)); al.paste(hd.getchannel('A'),(60,60)); sh=Image.new('RGBA',al.size,(0,0,0,0)); sh.putalpha(al); from PIL import ImageFilter; sh=sh.filter(ImageFilter.GaussianBlur(12)); im.paste(sh,(x0*2-60,top*2-50),sh); im.paste(hd,(x0*2,top*2),hd)
        cx=(x0+C)*2; ty=(top+73)*2; ft=T(24)
        d.text((cx,ty-3),name,font=ft,fill=(0,0,0),anchor='mm'); d.text((cx+1,ty+3),name,font=ft,fill=(120,92,54),anchor='mm'); d.text((cx,ty),name,font=ft,fill=c,anchor='mm'); d.text((cx,ty+38),base,font=B(13),fill=(190,176,148),anchor='mm')
        L=(bx0+17)*2; R=(bx1-17)*2; y=(by+15)*2; dim=(163,150,128); fg=(230,220,198); gr=(127,191,116)
        d.text((L,y),verd,font=SB(15),fill=gr); d.text((R,y+3),sure,font=B(13),fill=dim,anchor='ra'); d.text((L,y+36),price,font=SB(32),fill=fg); d.text((L,y+116),drop,font=B(15),fill=dim); y+=164
        for t in lines:
            g=t[0]=='+'; d.text((L,y),'+' if g else '–',font=SB(16),fill=gr if g else (207,91,69)); d.text((L+30,y),t[1:],font=B(15),fill=fg); y+=50
        y+=4; d.line([L,y,R,y],fill=(74,58,34),width=2); y+=12; d.text((L,y),'See matching listings',font=B(15),fill=fg); d.text((R,y+3),'press again',font=B(13),fill=dim,anchor='ra'); d.text((L,y+42),src,font=B(13),fill=dim); d.text((R,y+42),'Recent checks',font=B(13),fill=(200,169,106),anchor='ra')
        return im
    A=card((242,223,98),'Dread Trail','Dunerunner Sandals','Valuable','Fairly sure','2 divine','No sale in a day? Drop to 40-43 chaos',['-No movement speed','+160 energy shield','+112 life (tier 3)','+78% elemental resistance'],'StashSage, data to Dec 22')
    U=card((217,129,74),'Nightfall','Runemastered Glacial Fortress','Valuable','Market price','10 divine','No sale in a day? Drop to 9 divine',["-You're asking 1 exalted. Too low.",'+Up 100% this week'],'poe.ninja')
    o=Image.new('RGB',(1720,860)); o.paste(A,(0,0)); o.paste(U,(860,0)); o.save('relic-preview.png')
