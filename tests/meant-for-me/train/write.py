import json,sys
m=json.load(open(sys.argv[1]));w={k:v for k,v in m['w'].items() if abs(v)>=.05 and '|' not in k and '=' not in k}
parts=['=%d'%round(m['b']*100)]+['%s=%d'%(k,round(v*100)) for k,v in sorted(w.items())]
L=[];c=''
for p in parts:
    if len(c)+len(p)>150:L.append(c);c=''
    c+=p+'|'
L.append(c.rstrip('|'))
open('/tmp/meant/src/MeantWeights.cs','w').write('''namespace DrewOrbit;

// Made by tests/meant-for-me/train. Hundredths; more than zero leans towards a request. "^" is the start, "$" the end, "#" the length.
// Learned from the Cornell film dialogues, Creative Commons video transcripts, MASSIVE and CLINC150 (CC BY) and GODVIEW's own test phrases.
internal static class MeantWeights
{
    internal const string Text=
        "'''+'"+\n        "'.join(L)+'";\n}\n')
