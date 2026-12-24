"""Train an offline digit classifier for isolated dashboard glyphs."""
import random
import numpy as np
from PIL import Image, ImageFont, ImageDraw, ImageFilter
import torch
from torch import nn
random.seed(76)
torch.manual_seed(76)
torch.set_num_threads(3)
samples=[]
for face in ['arial','arialbd','segoeui','segoeuib','ariblk','tahoma','tahomabd']:
    font=ImageFont.truetype(face+'.ttf',60)
    for digit in range(10):
        im=Image.new('L',(80,90))
        ImageDraw.Draw(im).text((40,45),str(digit),255,font,anchor='mm')
        im=im.crop(im.getbbox())
        for _ in range(100):
            h=random.randint(7,46)
            glyph=im.resize((max(3,round(im.width*h/im.height)),h)).filter(ImageFilter.GaussianBlur(random.random()*.55))
            mask=np.asarray(glyph)>random.randint(75,182)
            y,x=np.where(mask)
            if not len(x):continue
            mask=mask[y.min():y.max()+1,x.min():x.max()+1]
            samples.append((np.asarray(Image.fromarray(mask).resize((12,16),Image.Resampling.NEAREST)).flatten(),digit))
x=torch.tensor(np.array([a for a,b in samples]),dtype=torch.float32)
y=torch.tensor([b for a,b in samples])
net=nn.Sequential(nn.Linear(192,48),nn.ReLU(),nn.Linear(48,10))
opt=torch.optim.Adam(net.parameters(),lr=.004)
for epoch in range(18):
    for ids in torch.randperm(len(x)).split(128):
        loss=nn.functional.cross_entropy(net(x[ids]),y[ids])
        opt.zero_grad()
        loss.backward()
        opt.step()
with open('digits.bin','wb') as out:
    for t in net.state_dict().values():out.write(t.numpy().astype('<f4').tobytes())
print(len(samples))
