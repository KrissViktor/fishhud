"""Train only on local report icons. Labels are verified separately before export."""
from pathlib import Path
import numpy as np, torch, struct, sys
from torch import nn
from PIL import Image
torch.manual_seed(76)
torch.set_num_threads(3)
files=sorted(Path(sys.argv[1]).glob("*.png"))
labels=Path(sys.argv[2]).read_text(encoding="utf-8-sig").strip().splitlines()
assert len(files)==len(labels)
names=sorted({l.split('|')[1] for l in labels})
def pixels(img,y,dx,dy):
    a=np.asarray(img.convert("RGB"),dtype=np.float32)
    return torch.tensor(a[y-64+dy:y+176+dy:10,65+dx:305+dx:10].flatten()/255)
X=[];Y=[];test=[]
for path,label in zip(files,labels):
    y,name=label.split('|')
    with Image.open(path) as im:
        im=im.crop((0,0,350,530))
        test.append(pixels(im,int(y),0,0))
        for dx in [-4,0,4]:
            for dy in [-5,0,5]:
                X.append(pixels(im,int(y),dx,dy))
                Y.append(names.index(name))
x=torch.stack(X);y=torch.tensor(Y)
net=nn.Sequential(nn.Linear(1728,64),nn.ReLU(),nn.Linear(64,len(names)))
opt=torch.optim.Adam(net.parameters(),lr=.004)
for i in range(160):
    loss=nn.functional.cross_entropy(net(x+torch.randn_like(x)*.025),y)
    opt.zero_grad()
    loss.backward()
    opt.step()
p=net(torch.stack(test)).softmax(1)
print(len(names),len(files),int((p.argmax(1)==y[::9]).sum()),p.max(1).values.min().item())
with open("cargo.bin","wb") as out:
    text="\n".join(names).encode()
    out.write(struct.pack("<I",len(text))+text)
    for t in net.state_dict().values():out.write(t.numpy().astype("<f4").tobytes())
