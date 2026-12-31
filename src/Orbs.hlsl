// The orbs that Drew picked on 2026-12-30: The eye, Star cloud, Storm, Swarm and Jellyfish.
// The first three are drawn in one pass. Swarm and Jellyfish are drawn as light, like the
// strands in Field.hlsl, and get their glow in a second pass.
cbuffer Animation : register(b0){
    float t, level, listening, thinking;
    float speaking, review, appearance, floating;
    float2 resolution;
    float dust, samples;
    float held,dx,dy,heat;
    float2 look;          // Where the mouse is, as seen from the orb. Up is positive.
    float blink, asleep;
};
#define small saturate(floating)
static const float TAU=6.28318530718;
float2 turn(float2 p,float a){float c=cos(a),s=sin(a);return float2(c*p.x+s*p.y,c*p.y-s*p.x);}
float wrap(float a,float b){return a-b*floor(a/b);}
float h1(float n){return frac(sin(n*127.1)*43758.5453);}
float h3(float3 p){p=frac(p*.1031);p+=dot(p,p.zyx+31.32);return frac((p.x+p.y)*p.z);}
float n3(float3 x){
    float3 i=floor(x),f=frac(x);f=f*f*(3-2*f);
    return lerp(lerp(lerp(h3(i),h3(i+float3(1,0,0)),f.x),lerp(h3(i+float3(0,1,0)),h3(i+float3(1,1,0)),f.x),f.y),
        lerp(lerp(h3(i+float3(0,0,1)),h3(i+float3(1,0,1)),f.x),lerp(h3(i+float3(0,1,1)),h3(i+float3(1,1,1)),f.x),f.y),f.z);
}
float fbm(float3 p){float a=.5,s=0;[unroll]for(int i=0;i<4;i++){s+=a*n3(p);p=p*2.03+7.1;a*=.5;}return s;}
float fb3(float3 p){return .55*n3(p)+.28*n3(p*2.1+3.)+.17*n3(p*4.3+9.);}
// n3 for the star cloud, which needs it 210 times for each point. StarNoise.cs works out h3 at the whole places, and the
// card smooths between them, so one look takes the place of eight h3. Part of the table: where it begins and which place that is.
Texture3D<float> whole:register(t2);
SamplerState linearSampler:register(s0);
float known(float3 x,float3 from){float3 i=floor(x),f=frac(x);f=f*f*(3-2*f);return whole.SampleLevel(linearSampler,(i-from+f+.5)/float3(34,34,50),0);}
float n3k(float3 x,int table){return table?known(x,-4.):n3(x);}
float fb3k(float3 p,int table){return .55*n3k(p,table)+.28*n3k(p*2.1+3.,table)+.17*n3k(p*4.3+9.,table);}
float3 aces(float3 x){return saturate(x*(2.51*x+.03)/(x*(2.43*x+.59)+.14));}
float energyOf(float3 c){return max(c.r,max(c.g,c.b));}
// Asleep is dim. A question for the person is gold, and serious mode is red, as in Field.hlsl.
float3 mood(float3 c){
    c=lerp(c,energyOf(c)*float3(1.14,.72,.27),review*.7);
    c*=lerp(1.,.34,asleep);c=lerp(c,dot(c,float3(.3,.55,.15)).xxx,asleep*.5);
    if(heat>0){
        float energy=energyOf(c),ember=smoothstep(.54,1.36,energy);
        c=lerp(c,float3(energy*1.13,energy*.022+.31*ember,energy*.064+.11*ember),heat);
    }
    return c;
}
// While it is dragged, the orb swells a little and trails behind.
float2 place2(float2 p){return held>.001?(p+float2(dx,-dy)*held*.13)/(1+.05*held):p;}
float4 finish(float3 c,float cover,float2 p,float2 pixel){
    float edge=smoothstep(0,.1,1-abs(p.y))*smoothstep(0,.14,1.5556-abs(p.x));
    c=max(mood(c),0)*edge;
    c+=(h1(dot(pixel,float2(.0137,.0711)))-.5)/255.*step(.004,energyOf(c)); // Hides steps in soft glows.
    float a=saturate(max(cover*edge,energyOf(c)));
    c=min(max(c,0),a);
    return abs(floating)<.5?float4(c,1):float4(c,a);
}
float2 spot(float2 pixel){return (pixel/resolution*2-1)*float2(14./9.,-1);}
float4 plane(uint id:SV_VertexID):SV_POSITION{return float4(id==2?3.:-1.,id==1?3.:-1.,0,1);}

// Every fiber of an iris. It follows the mouse and blinks, and its pupil moves with the voice.
float4 eye(float2 p,float2 pixel){
    float2 g=look*float2(.17,.1)+.018*float2(n3(float3(t*.7,1,1))-.5,n3(float3(t*.7,4,1))-.5)+thinking*float2(.07*sin(t*1.3),.09);
    float bl=max(blink,asleep*.72);
    float up=(.66+.05*listening)*(1.-1.0*bl),lo=.5*(1.-.62*bl);
    float x=p.x/1.36;float sh=1.-x*x;float lidU=up*pow(max(sh,0.),.82)+.03*x-.13*bl*2.,lidL=-lo*pow(max(sh,0.),1.05)-.0-.13*bl*.6;
    float ins=min(lidU-p.y,p.y-lidL);float open=smoothstep(-.004,.012,ins)*step(0.,sh);
    float2 q=p-g-float2(0,.02);float r=length(q),a=atan2(q.y,q.x),r0=.5;
    float pu=.165+.05*sin(t*.5)*.5+.05*listening+.09*level-.045*thinking;
    float rn=saturate((r-pu)/(r0-pu));
    float2 u=float2(cos(a),sin(a));
    float warp=n3(float3(u*3.,rn*2.))*1.4;
    float f1=n3(float3(u*(21.+warp),rn*1.6+warp)),f2=n3(float3(u*48.,rn*2.6)),f3=n3(float3(u*9.,rn*3.4+4.));
    float fib=pow(.6*f1+.4*f2,1.5)*1.75;
    float col=smoothstep(.36,.2,rn+.12*(f3-.5));
    float3 outc=lerp(float3(.02,.2,.34),float3(.1,.85,.95),fib);outc=lerp(outc,float3(.55,1.2,1.05),pow(fib,3.)*.35);
    outc=lerp(outc,outc.brg*float3(1.1,.55,1.25),thinking*.75);outc=lerp(outc,outc.grb*float3(.55,1.15,.85),listening*.4);
    float3 inc=lerp(float3(.45,.16,.02),float3(1.6,.92,.28),fib);
    float3 c=lerp(outc,inc,col);
    float crypt=smoothstep(.62,.8,n3(float3(u*7.+3.,rn*4.)))*smoothstep(.15,.4,rn)*smoothstep(1.,.7,rn);
    c*=1.-.62*crypt;
    c*=.42+1.05*smoothstep(1.02,.55,rn)*(.75+.5*sin(rn*3.14));
    c*=1.+1.1*level*(.5+.5*sin(rn*13.-t*11.));
    float gd=dot(q,normalize(float2(.5,-.8)));c*=.82+1.15*smoothstep(-.1,.45,gd/r0);
    c*=smoothstep(pu-.004,pu+.022,r);c*=smoothstep(r0+.012,r0-.055,r);
    float iris=smoothstep(r0+.01,r0-.004,r);
    float3 wh=float3(.17,.2,.25)*(.35+.8*smoothstep(1.35,.2,length(p*float2(.9,1.5))));
    wh*=.62*float3(.8,.95,1.15);wh*=smoothstep(r0-.05,r0+.13,r);
    c=lerp(wh,c,iris);
    float shade=smoothstep(.0,.21,lidU-p.y)*.86+.14;c*=shade;
    float2 w=turn(q+look*.02-float2(-.17,.19),.22);float win=smoothstep(.066,.058,abs(w.x))*smoothstep(.082,.074,abs(w.y));
    win*=smoothstep(.004,.009,abs(w.x))*smoothstep(.004,.009,abs(w.y-.01));
    c+=win*float3(.85,.95,1.05)*.88+exp(-dot(q-float2(.2,-.21),q-float2(.2,-.21))*620.)*float3(.7,.8,1.)*.7;
    c*=open;
    float el=abs(ins);float3 lc=lerp(float3(.16,.75,.95),float3(1.2,.75,.3),.5+.5*sin(p.x*2.2+t*.4));
    lc=lerp(lc,float3(.75,.4,1.3),thinking*.6);
    float ta=smoothstep(1.,.72,abs(x));c+=lc*(exp(-el*el*26000.)*1.05+exp(-el*30.)*.24*(1.+2.*level))*ta;
    float cr=abs(p.y-(up*1.16*pow(max(1.-x*x*.94,0.),.8)+.075+.04*x));c+=lc*exp(-cr*cr*30000.)*.42*smoothstep(1.,.35,abs(x))*step(0.,p.y);
    return float4(aces(c*1.02),open);}
float4 eyeOrb(float4 at:SV_POSITION):SV_TARGET{float2 p=spot(at.xy);float4 c=eye(place2(p),at.xy);return finish(c.rgb,c.a,p,at.xy);}

// A cloud of stars held in a glass ball.
float4 starCloud(float2 p,float2 pixel,int table){
    float r0=.66+.02*level;float r=length(p);float3 c=((float3)(0));float al=0.;
    if(r<r0){float zz=sqrt(r0*r0-r*r);float3 n=float3(p,zz)/r0;float T=1.;
        float sw=t*.16*(1.+2.*thinking);
        // Two of the noises drift with time. Their parts of the table move along.
        float drift1=t*.07,drift2=8.-t*.06;float3 from1=floor(drift1)-float3(3,3,37),from2=floor(drift2)-float3(3,3,45);
        for(int i=0;i<30;i++){float z=lerp(zz,-zz,(float(i)+h1(dot(pixel,float2(.071,.0113))))/30.);
            float3 q=float3(p,z)/r0;
            float rr=length(q);q.xy=turn(q.xy,.4);float ry=length(q.xz);q.xz=turn(q.xz,sw+1.7*(1.-ry)*(1.+thinking));
            float3 w=q*2.3;w+=1.1*float3(table>1?known(w+drift1,from1):n3(w+t*.07),n3k(w+4.,table),table>1?known(w+drift2,from2):n3(w+8.-t*.06));float d=fb3k(w*1.25,table);
            float arm=exp(-abs(q.y+.16*sin(q.x*3.+t*.2))*2.1);
            d=1.25*smoothstep(.47,.80,d*.80+.22*arm)*smoothstep(1.,.72,rr)*(1.+.8*level);
            float hu=n3k(w*.62+3.,table);
            float3 k=lerp(float3(1.3,.18,.55),float3(.12,.62,1.25),smoothstep(.36,.62,hu));
            k=lerp(k,float3(1.5,.62,.16),smoothstep(.5,.0,rr)*.85);k*=k*.9+.1;
            k=lerp(k,float3(.15,1.25,.9)*(.5+hu),listening*.5);
            float core=exp(-rr*rr*(17.-8.*level));
            c+=T*(d*d*k*.20+core*float3(1.5,1.05,.72)*(.022+.11*level));T*=1.-d*.10;
        }
        for(int j=0;j<2;j++){float s=j==0?17.:29.;float3 q=n*s*(j==0?1.:.8);q.xz=turn(q.xz,t*.05);
            float3 id=floor(q);float k=h3(id+float(j)*9.);float3 f=frac(q)-.5-.28*(float3(h3(id+1.),h3(id+2.),h3(id+3.))-.5);
            c+=T*step(.93,k)*exp(-dot(f,f)*90.)*(.6+.6*sin(t*2.+k*90.))*float3(1.2,1.25,1.5)*1.3;
        }
        float fr=pow(1.-n.z,3.2);c+=lerp(float3(.35,.55,1.1),float3(1.1,.4,.8),n.x*.5+.5)*fr*.62;
        float3 L=normalize(float3(-.55,.72,.5));c+=pow(saturate(dot(reflect(float3(0,0,-1),n),L)),60.)*float3(1.,1.,1.1)*.75;
        float arc=smoothstep(.035,.0,abs(length(p-float2(.03,-.04))-r0*.9))*smoothstep(.2,1.,dot(normalize(p),float2(-.6,.8)));
        c+=arc*.16;
        al=lerp(1.-T,1.,.62);}
    float d=max(r-r0,0.);c+=step(r0,r)*lerp(float3(.3,.4,1.),float3(1.,.3,.65),saturate(p.x+.5))*(exp(-d*24.)*.3+exp(-d*6.)*.1)*(1.+2.*level);
    return float4(aces(c*1.05),al);}
float4 starCloudOrb(float4 at:SV_POSITION):SV_TARGET{float2 p=spot(at.xy);float4 c=starCloud(place2(p),at.xy,0);return finish(c.rgb,c.a,p,at.xy);}
float4 starCloudLight(float4 at:SV_POSITION):SV_TARGET{float2 p=spot(at.xy);float4 c=starCloud(place2(p),at.xy,1);return finish(c.rgb,c.a,p,at.xy);}
float4 starCloudTables(float4 at:SV_POSITION):SV_TARGET{float2 p=spot(at.xy);float4 c=starCloud(place2(p),at.xy,2);return finish(c.rgb,c.a,p,at.xy);}

// Lightning caught in a glass ball.
float4 storm(float2 p,float2 pixel){
    float r0=.66,r=length(p),a=atan2(p.y,p.x);float3 c=((float3)(0));
    float3 A=lerp(float3(.32,.42,1.4),float3(.1,1.05,1.1),listening*.75),B=lerp(float3(1.35,.28,1.05),float3(1.35,.75,.2),thinking*.8);
    float rr=min(r/r0,1.);
    if(r<r0){float n=6.+floor(3.*level+1.5*thinking+.5);
        for(int i=0;i<10;i++){float f=float(i);float vis=saturate(n-f);if(vis<=0.)break;
            float sp1=f*2.399+t*(.21+.13*h1(f))*(h1(f+9.)>.5?1.:-1.)+1.1*sin(t*.33+f*1.7)+thinking*t*.35;
            float bend=(fb3(float3(r*3.2-t*1.3,f*5.,t*.8))-.5)*2.*rr+(n3(float3(r*15.-t*3.5,f*9.,t*3.1))-.5)*.36*sqrt(rr)+(n3(float3(r*44.,f*3.,t*9.))-.5)*.08;
            float da=wrap(a-sp1-bend*1.15+3.14159,TAU)-3.14159;float d=abs(da)*max(r,.02);
            float depth=.45+.55*h1(f+4.);float len=smoothstep(1.02,.9,rr);
            float fl=.62+.38*n3(float3(t*13.,f*7.,0));float w=.0021*(1.3-.7*rr)*(1.+level);
            float br=0.;{float d2=abs(wrap(a-sp1-bend*1.15-.42*smoothstep(.42,1.,rr)*(h1(f+2.)>.5?1.:-1.)-.25*(n3(float3(r*21.,f+30.,t*4.))-.5)+3.14159,TAU)-3.14159)*r;
                br=w*.55/(d2+.0025)*smoothstep(.4,.55,rr);}
            float g=(w/(d+.0016)+br)*vis*fl*depth*len;
            c+=g*lerp(A,B,smoothstep(.45,1.,rr))*(.85+.9*level);c+=pow(g,2.)*.25*((float3)(1.));
            float an=sp1+(fb3(float3(r0*3.2-t*1.3,f*5.,t*.8))-.5)*2.3;float2 e=float2(cos(an),sin(an))*r0*.965;
            c+=B*vis*fl*depth*.0013/(dot(p-e,p-e)+.0016);}
        float s=fbm(float3(p*3.,t*.3));c+=(A*.07+B*.05*rr)*s*(1.+2.*level);
        float z=sqrt(1.-rr*rr);float3 N=float3(p/r0,z);c+=lerp(A,B,.5+.5*sin(a+t*.3))*pow(1.-z,3.)*.62;
        c+=pow(saturate(dot(reflect(float3(0,0,-1),N),normalize(float3(-.55,.72,.5)))),70.)*.8;
        float cr=.105+.03*level;float k=smoothstep(cr+.006,cr-.006,r);float3 cn=float3(p/cr,sqrt(max(0.,1.-dot(p,p)/(cr*cr))));
        c=lerp(c,float3(.06,.05,.12)+A*pow(1.-cn.z,1.5)*1.5+((float3)(1.))*pow(saturate(dot(cn,normalize(float3(-.4,.6,.7)))),26.),k*.93);
        c+=A*exp(-max(r-cr,0.)*13.)*.36*(1.-k);}
    float d=max(r-r0,0.);c+=step(r0,r)*lerp(A,B,.5+.5*sin(a+t*.3))*(exp(-d*26.)*.32+exp(-d*6.)*.11)*(1.+2.*level);
    return float4(aces(c),r<r0?.62*smoothstep(1.,.985,rr):0.);}
float4 stormOrb(float4 at:SV_POSITION):SV_TARGET{float2 p=spot(at.xy);float4 c=storm(place2(p),at.xy);return finish(c.rgb,c.a,p,at.xy);}

struct Light{float4 pos:SV_POSITION;float4 energy:COLOR0;float2 shape:TEXCOORD0;};
float4 moved(float2 p){if(held>.001)p=p*(1+.05*held)-float2(dx,-dy)*held*.13;return float4(p*float2(9./14.,1),0,1);}
float4 grain(Light i):SV_TARGET{float d=dot(i.shape,i.shape);if(d>1)discard;return i.energy*exp(-d*4.5)*(1-d);}
float4 thread(Light i):SV_TARGET{float d=i.shape.x*i.shape.x;return i.energy*exp(-4.75*d)*(1-d);}
Texture2D<float4> tex:register(t0);
float4 glow(float4 at:SV_POSITION):SV_TARGET{
    float2 u=at.xy/resolution,q=.25/resolution;float4 e=0;
    [unroll]for(int i=0;i<4;i++)e+=.25*tex.SampleLevel(linearSampler,u+q*float2((i&1)?1:-1,(i&2)?1:-1),samples-1);
    float3 c=e.rgb+tex.SampleLevel(linearSampler,u,samples+1.).rgb*.55+tex.SampleLevel(linearSampler,u,samples+2.6).rgb*.5+tex.SampleLevel(linearSampler,u,samples+4.2).rgb*.42;
    return finish(aces(c*1.03),saturate(e.a),spot(at.xy),at.xy);
}

// 15,000 grains that fly in a new shape for each thing Godview is doing.
float3 flow(float3 p){return float3(sin(p.y*3.1+t*.9)+cos(p.z*2.3-t*.6),sin(p.z*2.9-t*.8)+cos(p.x*2.7+t*.7),sin(p.x*3.3+t*.5)+cos(p.y*2.1-t));
}
// All six corners of a grain share its place and color, so each grain is worked out once, before the drawing.
struct Grain{float2 place;float size;float3 energy;};
Grain grainOf(uint instance){Grain o;float N=15000.,i=float(int(instance)),f=i/N,k=h1(i*.731+.3),k2=h1(i*.317+7.);
    float y=1.-2.*(i+.5)/N,rr=sqrt(1.-y*y),a=i*2.39996323;float3 s=float3(cos(a)*rr,y,sin(a)*rr);
    // resting: a breathing flock
    float3 q=s*(.40+.30*pow(k,.35));q.xz=turn(q.xz,t*(.35+.35*k2));q.y*=.78;
    float3 A=q+.105*flow(q*1.5)+.05*flow(q*3.7+4.);A.x*=1.15;
    // listening: a dish that catches your voice
    float r1=sqrt(k)*.92,a1=a+t*.25;float3 L=float3(cos(a1)*r1,.50*r1*r1-.26+(.035+.16*level)*sin(r1*15.-t*7.)*(1.-.4*r1),sin(a1)*r1)+.012*flow(s*5.);
    // thinking: two strands that wind around each other
    float u=f*2.-1.,st=k2>.5?3.14159:0.;float a2=u*7.5+st+t*2.4;float r2=.33+.055*(k-.5)*2.+.03*sin(u*9.+t);
    float3 T=float3(u*1.22,cos(a2)*r2,sin(a2)*r2)+.03*flow(s*3.+u);if(k<.16){float m=(k/.16)*2.-1.;
        float u2=floor(u*17.+.5)/17.;float a3=u2*7.5+t*2.4;T=float3(u2*1.22,cos(a3)*.33*m,sin(a3)*.33*m);
    }
    T.xy=turn(T.xy,.2);
    // speaking: rings of sound
    float ring=floor(k*7.),r3=.2+.095*ring;float a4=a*1.0+t*(.25+.06*ring)*(wrap(ring,2.)<1.?1.:-1.);
    float am=.03+.30*level*(1.-ring*.09);r3=.16+.125*ring+.012*(k2-.5);float3 S=float3(cos(a4)*r3*1.2,am*sin(a4*4.+t*5.-ring*.75),sin(a4)*r3*1.1)+.006*flow(s*6.);
    // asleep: settled like dust
    float3 D=float3(cos(a)*sqrt(k)*.85,-.12+.012*sin(a*3.+t*.5),sin(a)*sqrt(k)*.85);
    float3 p=A;float w;w=smoothstep(k*.45,.55+k*.45,listening);p=lerp(p,L,w);
    w=smoothstep(k*.45,.55+k*.45,thinking);p=lerp(p,T,w);w=smoothstep(k*.45,.55+k*.45,speaking);
    p=lerp(p,S,w);w=smoothstep(k*.45,.55+k*.45,asleep);p=lerp(p,D,w);
    p.yz=turn(p.yz,.42+.08*sin(t*.4)-.36*thinking);p.xy=turn(p.xy,-.12);
    float z=1./(1.+(.9-p.z)*.24);float2 e=p.xy*z*1.06;
    o.size=(k2>.985?.016:.0062+.0035*k)*(.6+.75*z*z)*lerp(1.,1.5,small);
    float fr=saturate(.5+.55*p.z);float3 co=lerp(float3(1.35,.26,.2),float3(1.4,.8,.3),smoothstep(-.6,.55,p.y+.35*p.x+.4*(k-.5)));
    co=lerp(co,float3(1.1,.3,.85),smoothstep(.1,.95,length(p.xz))*.65);
    co=lerp(co,float3(.25,1.2,.85)*(.7+.6*k),listening*.7);co=lerp(co,lerp(float3(.3,.55,1.4),float3(1.2,.35,1.1),step(.5,k2)),thinking*.85);
    float tw=.7+.5*sin(t*3.+k*60.);o.energy=co*(.16+.75*fr*fr)*tw*(1.+.7*level)*(k2>.985?2.2:1.);
    o.place=e;return o;}
RWStructuredBuffer<Grain> grainsOut:register(u0);
StructuredBuffer<Grain> grains:register(t1);
[numthreads(60,1,1)]
void swarmGrains(uint3 id:SV_DispatchThreadID){grainsOut[id.x]=grainOf(id.x);}
Light swarm(uint id:SV_VertexID,uint instance:SV_InstanceID){Light o;Grain g=grains[instance];
    float2 c=float2(int(id)==1||int(id)==2||int(id)==4?1.:-1.,int(id)==2||int(id)==4||int(id)==5?1.:-1.);
    o.energy=float4(g.energy,0.);o.shape=c;o.pos=moved(g.place+c*g.size);return o;}

// A deep-sea jellyfish that swims in place.
float beat(float x){float s=frac(x);return s<.34?smoothstep(0.,.34,s):1.-smoothstep(.34,1.,s);
}
float squeeze(float d){return beat(t*(.36+.12*thinking)+.0-d*.16)*(.55+.2*listening+.1*thinking)*(1.-.75*asleep)+level*.35;
}
float3 bell(float u,float a){ // u: 0 top to 1 rim
    float b=squeeze(u);float open=1.-.34*b*smoothstep(.1,1.,u);
    float an=u*1.72;float r=.60*sin(an)*open;float y=.62*cos(an)*(1.+.16*b)-.05;
    r*=1.+.035*cos(a*8.)*smoothstep(.55,1.,u);
    y-=.035*(1.-cos(a*16.))*.5*smoothstep(.86,1.,u);return float3(cos(a)*r,y,sin(a)*r);
}
float3 place(float3 p){p.y+=.17+.045*sin(t*.72*3.14)-.02*level;p.x+=.03*sin(t*.4);
    p.xy=turn(p.xy,-.24+.05*sin(t*.33));p.xz*=1.;p.yz=turn(p.yz,.24);return p*.96;
}
float3 tent(float j,float s){ // 40 fine threads
    float a=j/40.*TAU+t*.05;float L=.72+.5*h1(j+2.);float3 q=bell(1.,a);float b=squeeze(1.+s*2.6);
    float k=s*L;
    q.xz*=1.-.32*smoothstep(0.,1.,s)+.16*b*(1.-s);q.y-=k;
    float w=s*(.055+.10*s);q.x+=w*sin(s*7.-t*1.9+j*.7)+.10*s*s*sin(t*.5);q.z+=w*cos(s*6.-t*1.6+j*1.3);
    return q;}
float3 arm(float j,float s){float a=j/5.*TAU+t*.09+.5;float3 q=float3(cos(a)*.13*(1.-.35*s),.16-s*.98,sin(a)*.13*(1.-.35*s));
    float w=.03+.13*s;q.x+=w*sin(s*5.2-t*1.5+j*2.1);q.z+=w*cos(s*4.6-t*1.3+j);
    return q;}
Light jelly(int id,int I,float part){Light o;float3 c=((float3)(0));float2 q=((float2)(0));
    float3 p,d;float w=.004,lum=1.;
    float3 M=lerp(float3(1.25,.22,.95),float3(.2,1.1,1.2),listening*.7),N=lerp(float3(.28,.4,1.4),float3(1.3,.55,.3),thinking*.55);
    if(part<.5){ // bell, a thin sheet of light
        int cx=I%96,cy=I/96;float2 k=float2(id==1||id==2||id==4?1.:0.,id==2||id==4||id==5?1.:0.);
        float a=(float(cx)+k.x)/96.*TAU,u=(float(cy)+k.y)/30.;
        float3 P=bell(u,a),Pa=bell(u,a+.02)-bell(u,a-.02),Pu=bell(min(u+.01,1.),a)-bell(max(u-.01,0.001),a);
        p=place(P);float3 o0=place(((float3)(0)));float3 n=normalize(cross(place(Pa)-o0,place(Pu)-o0)+1e-6);
        float fr=pow(1.-abs(n.z),2.);float rib=pow(.5+.5*cos(a*16.),10.);float spot=smoothstep(.62,.8,n3(float3(cos(a)*4.,u*8.,sin(a)*4.)));
        float wave=exp(-pow((u-frac(t*.36+.1)*1.3)*7.,2.));
        lum=.045+.46*fr+rib*.10*smoothstep(.1,.5,u)+spot*.13+.42*smoothstep(.93,1.,u)+wave*(.16+.5*level);
        c=lerp(lerp(N,M,smoothstep(.1,.95,u)),float3(1.3,1.,1.2),fr*.25)*lum*(p.z>0.?1.:.55);
        // glowing four-leaf heart inside
        o.pos=moved(p.xy);o.energy=float4(c,lum*.2);o.shape=((float2)(0));return o;
    }
    float seg=part<1.5?64.:part<2.5?56.:96.;float s=float(id/2)/seg,sd=(id%2==0)?-1.:1.;
    float j=float(I);
    if(part<1.5){p=place(tent(j,s));d=place(tent(j,s+.01))-place(tent(j,s-.01));
        w=lerp(.0056,.0022,s)*(1.+.5*small);float pu=pow(.5+.5*sin(s*16.-t*4.5+j),6.);
        lum=(.62*(1.-s*.85)+pu*(.4+1.6*level)*(1.-s))*(p.z>0.?1.:.5);c=lerp(M,N,s)*lum;
    }
    else if(part<2.5){float J=floor(j/9.),m=wrap(j,9.);float fr=(m-4.)/4.;float ss=s;
        float3 o1=float3(.045*fr*sin(ss*21.-t*2.+J+fr)+.05*fr*(1.-ss),.018*sin(ss*33.+m),.05*fr*cos(ss*19.-t*1.7+J));
        p=place(arm(J,ss)+o1*(1.-.55*ss));float3 p2=place(arm(J,ss+.01)+o1*(1.-.55*ss));
        d=p2-p;w=.0075*(1.-.6*s)*(1.+.4*small);lum=(.34+.5*level)*(1.-s)*smoothstep(0.,.1,s);
        c=lerp(float3(1.5,.62,.75),M,s)*lum;}
    else{float a=s*TAU;float k=j;float rr=(.13+.10*abs(cos(a*2.)))*(1.-.14*k)*(1.+.12*squeeze(.3)+.3*level);
        p=place(float3(cos(a)*rr,.33-.012*k,sin(a)*rr));float a2=a+.02;float r2=(.13+.10*abs(cos(a2*2.)))*(1.-.14*k)*(1.+.12*squeeze(.3)+.3*level);
        d=place(float3(cos(a2)*r2,.33-.012*k,sin(a2)*r2))-p;w=.0085;lum=.26+1.2*level;
        c=float3(1.5,.75,.65)*lum;}
    float2 nn=normalize(float2(d.y,-d.x)+1e-7);p.xy+=nn*sd*w;o.energy=float4(c,lum*.15);
    o.shape=float2(sd,0);o.pos=moved(p.xy);return o;}
Light jellyBell(uint id:SV_VertexID,uint instance:SV_InstanceID){return jelly(id,instance,0);}
Light jellyThreads(uint id:SV_VertexID,uint instance:SV_InstanceID){return jelly(id,instance,1);}
Light jellyArms(uint id:SV_VertexID,uint instance:SV_InstanceID){return jelly(id,instance,2);}
Light jellyHeart(uint id:SV_VertexID,uint instance:SV_InstanceID){return jelly(id,instance,3);}
