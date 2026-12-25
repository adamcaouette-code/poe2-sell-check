# Bakes every metal piece of the app into small pictures (one set per Windows display scale), so the app only copies pixels at run time.
import re, numpy as np, os
from PIL import Image, ImageFilter
src=open('relic.py').read().split("if __name__=='__main__':")[0]
g={}; exec(src,g)
S=4; C=g['C']; OUT='baked'; os.makedirs(OUT,exist_ok=True)
SC=[(100,1),(125,1.25),(150,1.5),(200,2)]
def save(im,name,mul=1):
    for tag,k in SC:
        k*=mul
        # premultiplied resize, so edges don't pick up a halo
        w,h=round(im.width/S*k),round(im.height/S*k); a=np.asarray(im).astype(np.float32); al=a[...,3:]/255; pm=np.dstack([a[...,:3]*al,a[...,3:]])
        ch=[np.asarray(Image.fromarray(pm[...,i],'F').resize((w,h),Image.LANCZOS)) for i in range(4)]; A=np.clip(ch[3],0,255); rgb=np.stack([np.clip(c/np.maximum(A/255,1e-3),0,255) for c in ch[:3]],-1)
        rgb[A<1]=0; Image.fromarray(np.dstack([rgb,A]).round().astype('uint8'),'RGBA').save(f'{OUT}/{name}_{tag}.png',compress_level=9)
P=10; BOT=40  # room around the header for its shadow
def padded(metal):
    c=Image.new('RGBA',((g['W']+2*P)*S,(g['H']+BOT)*S)); c.paste(metal,(P*S,0)); return c
base=padded(g['img']); al=base.getchannel('A'); H,W=al.height,al.width
shade=np.asarray(al.filter(ImageFilter.GaussianBlur(6*S))).astype(float)/255
shade=np.roll(shade,5*S,0); shade[:5*S]=0; shade*=.95
yy,xx=np.mgrid[0:H,0:W]; fx=np.minimum(np.clip((xx/S-0)/5,0,1),np.clip((W-xx)/S/5,0,1)); shade*=fx                 # dies out before the picture's edge
inb=(xx/S>=P+20)&(xx/S<P+370)&(yy/S>=109); t=yy/S-112; deep=.75*np.exp(-np.maximum(t,0)/11)*np.clip((g['H']+BOT-yy/S)/8,0,1)
shade=np.where(inb,1-(1-shade)*(1-deep),shade*np.clip((g['H']+18-yy/S)/8,0,1))
sh=np.zeros((H,W,4),'uint8'); sh[...,3]=np.clip(shade*255,0,255); under=Image.fromarray(sh,'RGBA')
def full(c): m=g['img'] if c is None else Image.alpha_composite(Image.alpha_composite(g['img'],g['glow'](c)),g['gem'](c)); return Image.alpha_composite(under,padded(m))
# rarities, in this order: Normal Magic Rare Unique Gem Currency other
cols=[(200,200,200),(143,143,255),(242,223,98),(217,129,74),(60,190,180),(190,175,140),(105,112,118)]
for i,c in enumerate(cols): save(full(c),'head%d'%i,.76)  # one finished header per rarity, at the compact card's size
# braided rail, 150 long, second half mirrored so it repeats without a seam
lit=Image.fromarray(np.clip(g['lit'],0,255).astype('uint8')); seg=lit.crop((57*S,38*S,132*S,49*S)).resize((75*S,7*S),Image.LANCZOS).point(lambda q:int(q*.85)); r=Image.new('RGB',(150*S,7*S)); r.paste(seg,(0,0)); r.paste(seg.transpose(Image.FLIP_LEFT_RIGHT),(75*S,0))
r=r.crop((0,0,150*S,5*S)).convert('RGBA'); save(r,'railh'); save(r.rotate(90,expand=True),'railv')
# window title bar and button, same sculpting with a flatter shape
def flat(W,H,build,seed):
    s=src.replace('W,H=390,122',f'W,H={W},{H}').replace('default_rng(11)',f'default_rng({seed})')
    a=s.index('body=['); b=s.index('# wear: dents'); s=s[:a]+build+s[b:]
    s=re.sub(r'pool=.*',f'pool=.66',s); s=s.replace('*(1-rust*.8)*pool)','*(1-rust*.8)*.8)').replace('[...,None]*np.array([255,214','[...,None]*np.array([255,214')
    s=s.replace('rng.uniform(10,380),rng.uniform(36,116)',f'rng.uniform(6,{W-6}),rng.uniform(2,{H-2})'); s=s[:s.index('def gem(')]
    q={}; exec(s,q); return q['img']
def feather(im,n):
    a=np.asarray(im).astype(float).copy(); a[...,3]*=np.clip(np.arange(im.width)/(n*S),0,1)[None]; return Image.fromarray(a.astype('uint8'),'RGBA')
bar='''
M=np.ones((H*S,W*S),bool); body=poly([(0,0),(W,0),(W,H),(0,H)]); h=np.zeros((H*S,W*S))
yy0=np.mgrid[0:H*S,0:W*S][0]; dd=np.minimum(yy0,H*S-1-yy0); h+=np.sin(np.clip(dd/(4*S),0,1)*np.pi/2)*6
plate=poly([(44,8),(W-44,8),(W-44,H-8),(44,H-8)]); h+=up(poly([(40,4.5),(W-40,4.5),(W-40,H-4.5),(40,H-4.5)]),2)*2; h-=up(plate,2.5)*5
for f in(lambda p:p,mx):
    h-=up(poly(f([(22,7),(33,H/2),(22,H-7),(11,H/2)])),2)*4; h+=up(poly(f([(22,13),(28.5,H/2),(22,H-13),(15.5,H/2)])),3)*4.6
'''
b=flat(1000,46,bar,5); save(b.crop((0,0,250*S,46*S)),'barl'); save(feather(b.crop((750*S,0,1000*S,46*S)),70),'barr')
m=b.crop((250*S,0,550*S,46*S)); mm=Image.new('RGBA',(600*S,46*S)); mm.paste(m,(0,0)); mm.paste(m.transpose(Image.FLIP_LEFT_RIGHT),(300*S,0)); save(mm,'barm')
btn='''
B=[(3,0),(W-3,0),(W,3),(W,H-3),(W-3,H),(3,H),(0,H-3),(0,3)]; M=poly(B); plate=poly([(6,5),(W-6,5),(W-6,H-5),(6,H-5)]); h=up(M,3)*6; h-=up(plate,2)*3.6
'''
b=flat(420,36,btn,8); save(b.crop((0,0,200*S,36*S)),'btnl'); save(feather(b.crop((220*S,0,420*S,36*S)),30),'btnr')
