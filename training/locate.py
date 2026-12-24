"""Run both lower-right crops and report predicted field centers in screen pixels."""
import sys
import json
from PIL import Image
import torch
from gauges import model, sample, fields, grid

@torch.no_grad()
def locate(net, frame):
    w,h=frame.size
    size=round(640*h/2160)
    candidates=[]
    for width in (size,round(size*1.8)):
        crop=frame.crop((w-width,h-size,w,h)).convert("L").resize((320,320))
        x,_=sample((crop,[]),False)
        logits=net(x[None])[0].flatten(1)
        prob=torch.nn.functional.pad(logits,(0,1),value=6.).softmax(1)
        scores,ids=prob.max(1)
        if (ids[:3]==1600).any(): continue
        result={}
        for name,i in zip(fields,ids):
            if i==1600:
                result[name]=None
            else:
                u,v=grid.reshape(-1,2)[i].tolist()
                result[name]=[round(w-width+u*width/320),round(h-size+v*size/320)]
        candidates.append((float(scores[:3].log().sum()),result))
    return max(candidates,key=lambda c:c[0])[1] if candidates else None

if __name__=="__main__":
    net=model()
    net.load_state_dict(torch.load(sys.argv[1],weights_only=True,map_location="cpu")["weights"])
    net.eval()
    for path in sys.argv[2:]:
        with Image.open(path) as im:
            print(json.dumps(locate(net,im)))
