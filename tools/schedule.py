"""Replay Game.SimEveryTick at ideal constant render rates, float32 arithmetic."""
from ctypes import c_float
def f(v): return c_float(v).value
def run(fps,scale):
    remain=0
    sub=steps=zeros=paired=0
    waiting=False
    for frame in range(30*fps):
        remain=f(remain+min(f(scale/fps),f(.2)))
        if remain<f(1/60):
            zeros+=1
            if waiting: paired+=1
            waiting=False
        else:
            while remain>=f(1/60):
                sub=(sub+1)%12
                if not sub:
                    steps+=1
                    waiting=True
                remain=f(remain-f(1/60))
    return steps,zeros,paired
if __name__=='__main__':
    print('fps scale positive zero positive_followed_by_zero')
    for fps in [60,120,144,165,180,240]:
        for scale in (1,2,3):
            print(fps,scale,*run(fps,scale))
