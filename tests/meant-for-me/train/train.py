import sys,re,random,json,warnings,numpy as np,scipy.sparse as sp;warnings.filterwarnings('ignore')
from data import split
from sklearn.feature_extraction.text import CountVectorizer
from sklearn.linear_model import LogisticRegression
def words(t):
    t=t.lower().replace("'",'').replace('\u2019','');return re.sub(r'[^a-z0-9]+',' ',t).split()
def feats(t):
    w=['0' if x.isdigit() else x for x in words(t)[:40]];s=['^']+w+['$']
    o=set(w)|{a+' '+b for a,b in zip(s,s[1:])}
    if len(w)>1:o.add('^ '+w[0]+' '+w[1])
    n=len(w);o.add('#'+str(n if n<8 else 8+min(3,(n-8)//5)));return list(o)
rd=lambda p:[l for l in open(p,encoding='utf-8').read().split('\n') if words(l)]
A,D,N,M=split();random.seed(1)
for k in A:A[k]=A[k]+D[k]
for k in N:N[k]=N[k]+M[k]
G=dict(r=rd('gen/requests.txt'),tv=rd('gen/tv.txt'),talk=rd('gen/talk.txt'))
B=dict(req=rd('blind/requests.txt'),tal=rd('blind/talk.txt'))
if 'blind' in sys.argv:G['r']+=B['req'];G['talk']+=B['tal']
def fit(C,gw,out=None):
    Xs=[];y=[];sw=[]
    def add(l,c,total):
        for t in l:
            if words(t):Xs.append(t);y.append(c);sw.append(total/len(l))
    add(A['pc'],1,12000);add(A['mas'],1,10000);add(A['cl'],1,10000);add(G['r'],1,gw)
    add(random.sample(N['mov'],60000),0,20000);add(N['yt'],0,8000);add(G['tv'],0,gw);add(G['talk'],0,gw)
    V=CountVectorizer(analyzer=feats,binary=True,min_df=2);X=V.fit_transform(Xs)
    m=LogisticRegression(l1_ratio=1,C=C,solver='liblinear',max_iter=300).fit(X,y,sample_weight=np.array(sw))
    a=m.decision_function(V.transform(B['req']));b=m.decision_function(V.transform(B['tal']))
    nz=np.flatnonzero(np.abs(m.coef_[0])>=.05)
    print(C,gw,len(nz),[(round(np.quantile(a,q),2),round(100*float((b<np.quantile(a,q)).mean()))) for q in (.02,.04,.06,.1)],flush=True)
    if out:
        f=V.get_feature_names_out();json.dump(dict(b=float(m.intercept_[0]),w={f[i]:round(float(m.coef_[0][i]),2) for i in nz}),open(out,'w'))
if __name__=='__main__':
    if len(sys.argv)>3:fit(float(sys.argv[1]),float(sys.argv[2]),sys.argv[3])
    else:
        for C,g in ((.3,15000),(.3,40000),(1,15000)):fit(C,g)
