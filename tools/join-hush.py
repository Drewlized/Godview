# Joins Hush's three ONNX parts into one that keeps its memory between blocks. Weights are unchanged.
import onnx,sys
from onnx import helper as h,TensorProto as T
D,out=sys.argv[1:3];nodes=[];inits=[];hs=[];hn=[];k=0
shared={"feat_erb","feat_spec","emb","e0","e1","e2","e3","c0"}
for part in("enc","erb_dec","df_dec"):
    g=onnx.load(f"{D}/{part}.onnx").graph;keep=shared|{"m","coefs"}
    r=lambda n:n if not n or n in keep else part+"/"+n
    for i in g.initializer:i.name=r(i.name);inits.append(i)
    drop={}
    for n in g.node:
        if n.op_type=="Pad":drop[n.output[0]]=n.input[0]
    for n in g.node:
        if n.op_type=="Pad":continue
        n.name=part+"/"+n.name
        ins=[r(drop.get(i,i)) for i in n.input];outs=[r(o) for o in n.output]
        if n.op_type=="GRU":ins[5]=f"h{k}";outs[1]=f"n{k}";k+=1
        del n.input[:],n.output[:];n.input.extend(ins);n.output.extend(outs);nodes.append(n)
# one memory tensor [5,1,256] in and out
nodes=[h.make_node("Split",["memory"],[f"h{i}" for i in range(k)],name="split",axis=0)]+nodes+[h.make_node("Concat",[f"n{i}" for i in range(k)],["memory_after"],name="join",axis=0)]
v=lambda n,s:h.make_tensor_value_info(n,T.FLOAT,s)
g=h.make_graph(nodes,"hush",[v("feat_erb",[1,1,"F",32]),v("feat_spec",[1,2,"F",64]),v("memory",[k,1,256])],[v("m",[1,1,"S",32]),v("coefs",[1,"S",64,10]),v("memory_after",[k,1,256])],inits)
# drop what nobody uses any more
used={o.name for o in g.output};live=[]
for n in reversed(g.node):
    if any(o in used for o in n.output if o):live.append(n);used|=set(n.input)
live.reverse();del g.node[:];g.node.extend(live)
for i in [i for i in g.initializer if i.name not in used]:g.initializer.remove(i)
m=h.make_model(g,opset_imports=[h.make_opsetid("",14)],producer_name="hush, joined");m.ir_version=8
onnx.checker.check_model(m,full_check=True)
onnx.save(m,out);print(k,len(live),"nodes")
