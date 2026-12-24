"""Offline lower-right gauge field locator. No frame capture or upload."""
import argparse, random, math
from pathlib import Path
from functools import lru_cache
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
import torch
from torch import nn

fields = ("speed", "fuel", "capacity", "odometer")
N = 160
random.seed(74)
torch.manual_seed(74)
torch.set_num_threads(4)
@lru_cache(None)
def font(size, bold):
    return ImageFont.truetype("arialbd.ttf" if bold else "arial.ttf", size)

def synthetic():
    r = random.randint
    im = Image.new("L", (320,320), r(15,100))
    draw = ImageDraw.Draw(im)
    x,y = r(102,164),r(100,182)
    radius = r(78,116)
    if random.random()<.7:
        draw.arc((x-radius,y-radius,x+radius,y+radius),148,385,165,2)
    for i in range(9):
        a = math.radians(155+i*29)
        draw.text((x+radius*.85*math.cos(a),y+radius*.85*math.sin(a)),str(i),r(100,190),font(10,False),anchor="mm")
    fx,fy = min(296,x+radius+r(12,48)),y+r(-46,12)
    ox,oy = x+r(-24,20),y+r(42,84)
    centers = [(x,y),(fx,fy-9),(fx,fy+9),(ox,oy)]
    cap = r(40,1200)
    vals = [str(r(0,240)).zfill(3),str(r(0,cap)),str(cap),random.choice([str(r(0,99999)).zfill(5),"%.2f"%random.uniform(1,9999)])]
    draw.line((fx-12,fy,fx+12,fy),180,1)
    draw.text((x,y+31),"KM/H",180,font(10,True),anchor="mm")
    for i,(p,v,s) in enumerate(zip(centers,vals,[r(31,46),11,11,r(12,16)])):
        draw.text(p,v,r(110,175) if i==2 else r(180,255),font(s,True),anchor="mm")
    return im,centers

def real(path):
    # Annotated Majestic window, 1916 x 1079. Only use the dial area.
    im = Image.open(path)
    assert im.size==(1916,1079), im.size
    return im.crop((1596,759,1916,1079)).convert("L"),[(128,142),(270,111),(270,129),(120,205)]

def alternate(path,wide):
    with Image.open(path) as im:
        assert im.size==(3840,2160)
        if wide:
            crop=im.crop((2688,1520,3840,2160))
            points=[(83,282),(193,282),(209,282),(-1,-1)]
        else:
            crop=im.crop((3200,1520,3840,2160))
            points=[(227,233),(232,269),(261,269),(-1,-1)]
        return crop.convert("L").resize((320,320)),points

def sample(pair, augment=True):
    im,points=pair
    if augment:
        dx,dy=random.randint(-15,15),random.randint(-14,14)
        im=im.transform(im.size,Image.Transform.AFFINE,(1,0,-dx,0,1,-dy),fillcolor=55)
        points=[(x+dx,y+dy) if x>=0 else (x,y) for x,y in points]
        im=im.filter(ImageFilter.GaussianBlur(random.random()*.9))
    data=torch.tensor(np.asarray(im.resize((N,N))),dtype=torch.float32)/255
    return (data-data.mean())[None],torch.tensor(points,dtype=torch.float32)

def batch(pairs,augment=True):
    return tuple(map(torch.stack,zip(*(sample(p,augment) for p in pairs))))

def model():
    return nn.Sequential(nn.Conv2d(1,12,5,2,2),nn.ReLU(),nn.Conv2d(12,20,3,2,1),nn.ReLU(),
        nn.Conv2d(20,24,3,padding=1),nn.ReLU(),nn.Conv2d(24,24,3,padding=2,dilation=2),nn.ReLU(),
        nn.Conv2d(24,24,3,padding=4,dilation=4),nn.ReLU(),nn.Conv2d(24,4,1))

grid=torch.stack(torch.meshgrid(torch.arange(40),torch.arange(40),indexing="xy"),-1)*8
def fit(net,x,y,epochs,lr):
    opt=torch.optim.Adam(net.parameters(),lr)
    scores=(-((grid-y[:,:,None,None])**2).sum(-1)/55).flatten(2)
    targets=torch.cat([scores,torch.where(y[:,:,:1]<0,20.,-40.)],2).softmax(-1)
    for _ in range(epochs):
        for ids in torch.randperm(len(x)).split(24):
            pred=net(x[ids]).flatten(2)
            pred=nn.functional.pad(pred,(0,1),value=6.)
            loss=-(targets[ids]*pred.log_softmax(-1)).sum(-1).mean()
            opt.zero_grad()
            loss.backward()
            opt.step()

@torch.no_grad()
def evaluate(net,x,y,label):
    coords=torch.cat([grid.reshape(-1,2),torch.tensor([[-1,-1]])])
    pos=coords[nn.functional.pad(net(x).flatten(2),(0,1),value=6.).argmax(-1)]
    print(label, "mean pixel error", (pos-y).norm(dim=-1).mean(0).tolist(),flush=True)
    if len(x)==1: print("centers",pos.tolist(),flush=True)

if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("frame")
    parser.add_argument("extra",nargs=3)
    parser.add_argument("--out",type=Path,required=True)
    args=parser.parse_args()
    pair=real(args.frame)
    net=model()
    train=batch([synthetic() for _ in range(720)])
    test=batch([synthetic() for _ in range(96)],False)
    fit(net,*train,10,.003)
    evaluate(net,*batch([pair],False),"unseen real")
    wide,repeat,compact=[alternate(p,i<2) for i,p in enumerate(args.extra)]
    fit(net,*batch([pair,wide,compact]*96+[synthetic() for _ in range(192)]),10,.001)
    evaluate(net,*batch([repeat],False),"repeated horizontal")
    evaluate(net,*batch([compact],False),"training compact")
    evaluate(net,*test,"held-out synthetic")
    evaluate(net,*batch([pair],False),"training frame")
    args.out.parent.mkdir(parents=True,exist_ok=True)
    torch.save(dict(weights=net.state_dict(),fields=fields),args.out)
