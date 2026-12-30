from pathlib import Path
import runpy,sys
import numpy as np
import wave
source=Path(sys.argv[1]); engine=Path(sys.argv[2])
m=runpy.run_path(str(source))
levels=np.zeros(2000)
levels[200:270]=.8
levels[410:515]=.25
levels[1100:1200]=.1
assert np.max(np.abs(np.array(m["find_attacks"](levels))-[2000,4100,11000])) <= 50
print("PASS Measured numerical vocal entrances within 50 ms")
assert m["find_attacks"](np.zeros(1000)) == []
f=Path(__file__).parent/"build"/"temp"/"silent-model-test.wav"
with wave.open(str(f),"wb") as s:
 s.setnchannels(1);s.setsampwidth(2);s.setframerate(16000);s.writeframes(bytes(32000*23))
assert m["analyse"](f,engine,True,23000)==[]
print("PASS Silence handled by local decoder")
guide=runpy.run_path(str(source.with_name("Coach.py")))
assert np.count_nonzero(guide["analyse"](f,engine,True,23000))==0
print("PASS No reference pitches from silent voice data")
# Test period estimation on mathematical impulses, without producing any sound.
for period in (25,61):
    series=np.zeros(8820,dtype=np.float32)
    series[::period]=1
    estimates=guide["pitch_contour"](np.repeat(series,5))
    expected=6900+1200*np.log2(8820/period/440)
    assert abs(np.median(estimates)-expected)<5,estimates
    print("PASS Recovered numerical period of",period,"samples")
import torch
from demucs.apply import apply_model
separator=m["load_separator"](engine)
assert np.array_equal(separator(np.zeros((44100,2),dtype=np.float32)),np.zeros(44100))
model=dict(zip(separator.__code__.co_freevars,[x.cell_contents for x in separator.__closure__]))["model"]
with torch.inference_mode():
 out=apply_model(model,torch.zeros(1,2,44100),device="cuda" if torch.cuda.is_available() else "cpu",shifts=0,split=True,segment=7,overlap=.25,num_workers=0)
 assert torch.isfinite(out).all()
 print("PASS Cached Demucs model validated on silent tensor", out.shape)

