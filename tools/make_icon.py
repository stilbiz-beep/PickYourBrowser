import sys
from PIL import Image, ImageDraw
S=1024
img=Image.new("RGBA",(S,S),(0,0,0,0))
# gradient
grad=Image.new("RGBA",(S,S))
gp=grad.load()
for y in range(S):
    for x in range(S):
        t=(x+y)/(2*S)
        r=int(0x2F+(0x8B-0x2F)*t); g=int(0x7C+(0x5C-0x7C)*t); b=int(0xFF+(0xF6-0xFF)*t)
        gp[x,y]=(r,g,b,255)
mask=Image.new("L",(S,S),0)
ImageDraw.Draw(mask).rounded_rectangle([40,40,S-40,S-40],radius=220,fill=255)
img.paste(grad,(0,0),mask)
d=ImageDraw.Draw(img)
# three option cards with number dots
for i,y in enumerate([250,450,650]):
    a=255 if i==0 else 170
    d.rounded_rectangle([220,y,S-220,y+150],radius=50,fill=(255,255,255,a))
    d.ellipse([255,y+35,335,y+115],fill=(0x2F+40*i,0x7C,0xFF,255))
    d.rounded_rectangle([370,y+55,S-280,y+95],radius=20,fill=(0x40,0x50,0x90,120))
sizes=[16,20,24,32,40,48,64,128,256]
img.save(sys.argv[1],sizes=[(s,s) for s in sizes])
img.resize((256,256),Image.LANCZOS).save(sys.argv[2])
