// Orbit. Positions and tangent vectors evaluated in three dimensions.
// Project into a supersampled light buffer. No textures or stored animation.
cbuffer Animation : register(b0){
    float t, amplitude, listening, thinking;
    float speaking, review, appearance, floating;
    float2 resolution;
    float dust, samples;
    float held,dx,dy,heat;
};
#define style fmod(appearance,16.0)
#define design floor(appearance/16.0)
static const float TAU=6.28318530718;
float2 rotate2(float2 p,float a){float c=cos(a),s=sin(a);return float2(p.x*c-p.y*s,p.x*s+p.y*c);}
float radius(){return 0.59+.016*sin(1.73*t)+.082*amplitude+.018*listening-.047*thinking;}
float spin(){return -.31+.101*sin(.72*t);}
float2 ring(float a,float j){
    float x=(1.21-.102*j+.024*sin(t+j))*cos(a);
    float y=(.248+j*.047+.054*sin(t+j)+thinking*.19)*sin(a);
    return rotate2(float2(x,y),-.33+.085*sin(t*.62)+.084*j);
}
float3 surface(float a,float h,float ply){
    float s=sin(a),c=cos(a), u=cos(h),v=sin(h);
    float swell=sin(3*a+v*3.46+t*.62)+.43*cos(5*a-v*7+t*2.25)+.22*sin(8*a+v*4-t);
    float breath=amplitude*.065+.085;
    float x=u*c,z=u*s;
    float y=v+u*u*(.166+.104*amplitude)*sin(2*a-1.07*t+1.58*h)+.067*u*sin(4*a+t+3*h);
    float3 p=float3(x,y,z)*(1+swell*u*breath);
    p.yz=rotate2(p.yz,.23*sin(.75*t)+.17);
    if(ply>.5){
        float k=h*.655;
        p=float3(c,k*.26+(.25+.06*amplitude)*sin(2*a+1.23*t+.75*k)+.16*cos(3*a-.78*t-.56*k),s);
        p*=(.918+.054*sin(t+k*2)+.048*s);
    }
    if(design==1){
        // A torus of braided luminous fibers, viewed at an oblique angle.
        float b=h*2.01+3*a-t*.86;
        float band=.285+.055*sin(5*a-1.44*t)+amplitude*.11;
        float rad=.907+band*cos(b);
        p=float3(rad*c,rad*s,band*sin(b)+.165*sin(3*a+t));
        p.yz=rotate2(p.yz,.64+.188*sin(.62*t));
        if(ply>.5)p=float3(.24*u*c,.24*u*s,.24*v);
    }
    if(design==2){
        // Trefoil wound around two axes with depth-dependent brightness.
        float b=3*a+t*.44;
        float rad=.89+.335*cos(b)+.122*cos(h*2.);
        float turn=2*a+.126*sin(h*2.);
        p=float3(rad*cos(turn),rad*sin(turn),.42*sin(b)+.21*sin(2*h));
        p.yz=rotate2(p.yz,.36*sin(.57*t));
        p.xy=rotate2(p.xy,t*.13);
        if(ply>.5)p*=.59;
    }
    if(design==3){
        // Intersecting gyroscope bands suspended around a breathing core.
        float group=floor((h+1.57)*.959);
        float band=frac((h+1.57)*.959)-.5;
        p=float3(c,s,band*.21)*(1.035+band*.125);
        p.yz=rotate2(p.yz,1.19+.235*sin(t+group*2.1));
        p.xy=rotate2(p.xy,group*1.047+t*.197);
        if(ply>.5)p=.535*float3(c*u,v,u*s)*(1+.08*sin(5*a+t*2));
    }
    // Each family uses the same ribbon mesh. The inner ply is a second, offset surface.
    if(design==4){ // Lotus
        float petal=.5+.5*cos(6*a+t*.36+1.3*v);
        float r=(.52+.65*petal)*(.76+.24*u)+.09*v;
        p=float3(r*c,r*s,.5*v+.26*sin(6*a+t*.36)*u);
        p.yz=rotate2(p.yz,.34+.19*sin(t*.53));
        if(ply>.5)p=.34*float3(u*c,v,u*s);
    }
    if(design==5){ // Möbius
        float b=a*.5+t*.54;
        float w=.33*v;
        p=float3((.85+w*cos(b))*c,(.85+w*cos(b))*s,w*sin(b)+.24*sin(2*a-t*.65));
        p.yz=rotate2(p.yz,.78+.12*sin(t));
        if(ply>.5)p*=.61;
    }
    if(design==6){ // Helix
        float k=cos(a),b=k*5+t*1.3+.28*v;
        float r=.46+.14*v;
        p=float3(k*1.19,r*cos(b)*s,r*sin(b)*s);
        p.xy=rotate2(p.xy,.83+.12*sin(t*.7));
        if(ply>.5)p*=float3(.59,.59,.8);
    }
    if(design==7){ // Nova
        float spike=pow(.5+.5*cos(9*a+2*v+t*.83),4.);
        p=float3(u*c,v,u*s)*(.77+.5*spike*u+.1*sin(h*8-t));
        p.yz=rotate2(p.yz,1.22);
        p.xy=rotate2(p.xy,.2*t);
        if(ply>.5)p*=.53;
    }
    if(design==8){ // Veil
        float k=cos(a);
        p=float3(1.18*k,(.42*sin(4*k-t*1.22+2*h)+.29*v)*s,.59*u*s);
        p.xy=rotate2(p.xy,.28*sin(t*.45));
        if(ply>.5)p.y*=-.83;
    }
    if(design==9){ // Facet
        float3 q=float3(c*u,v,s*u);
        p=.72*q/pow(dot(pow(abs(q),8.),float3(1,1,1)),.125);
        p.xz=rotate2(p.xz,t*.35);
        p.yz=rotate2(p.yz,.57+.21*cos(t*.6));
        if(ply>.5)p*=.58;
    }
    if(design==10){ // Infinity
        float b=2*h+t*.6;
        p=float3(1.04*c,.55*sin(2*a),.44*s)+.19*float3(c*cos(b),sin(b),s*cos(b));
        p.xy=rotate2(p.xy,.35+.21*sin(t*.49));
        if(ply>.5)p*=.7;
    }
    if(design==11){ // Lens
        float r=.91+.38*v;
        p=float3(r*c,r*s,.1*sin(3*a-t*1.25+3*h));
        p.yz=rotate2(p.yz,1.23+.12*sin(t*.76));
        if(ply>.5)p=.57*float3(c*u,v,u*s);
    }
    p.xy=rotate2(p.xy,spin());
    if(held>.001){
        p*=1+held*(.043*sin(6*a+3*h-5*t)+.04*cos(5*h+3*t)+.045);
        p.xy-=float2(dx,dy)*held*(.13+.07*p.z);
    }
    return p*radius();
}
struct VOut{ float4 pos:SV_POSITION; float4 energy:COLOR0; float2 shape:TEXCOORD0; };
// Both edges of a strand share its middle, so each middle is worked out once, before the drawing.
struct Middle{float2 p,across;float3 energy;float width;};
Middle middle(uint at,uint layer){
    Middle o;
    float a=at*(TAU/384);
    float2 p,d;
    float light,width,cover=0,orbit=0;
    float small=saturate(floating);
    if(layer<130){
        float ply=step(106.,layer);
        float f=(layer-106*ply)/(105.-82.*ply);
        float h=(f-.5)*3.12;
        float3 loc=surface(a,h,ply);
        p=loc.xy;
        d=surface(a+.008,h,ply).xy-surface(a-.008,h,ply).xy;
        float front=saturate(.5+.88*loc.z);
        float luminous=.53+.47*pow(.5+.5*cos(h*6.-2*t),3.);
        float crest=pow(.5+.5*cos(2*a+3*h-t),4.);
        float pulse=sin(a*5.+h*3.8+t*.9)*.5+.5;
        width=lerp(.0042,.0068,small)*(1+.21*front);
        light=(.146+.72*front*front)*luminous*(.51+pulse*.68+.48*crest);
        if(ply>.5)light=(.14+.38*front)*max(0.,sin(f*3.14159))*(.61+.39*crest);
        light*=lerp(.90,.78,small);
        if(design>0)light*=ply>.5?1.8:(design==2?.54:1.28);
        cover=ply>.5?0:.39;
    }else{
        float j=layer-130;
        p=ring(a,j); d=ring(a+.008,j)-ring(a-.008,j);
        float age=frac((t*(.53+.16*j)+2.85+j*1.76-a)/TAU);
        float near=smoothstep(.43,.68,length(p));
        orbit=(j==0?.81:.32)*(.42+.58*(1-age))*(sin(a)<0?near:(.28+.72*near));
        if(j>0)orbit+=.69*exp(-22*age);
        light=0;width=lerp(.0063,.011,small)*(1-.18*j);
    }
    o.p=p;o.across=normalize(float2(d.y,-d.x)+.00000001);
    o.energy=float3(light,cover,orbit);o.width=width;
    return o;
}
RWStructuredBuffer<Middle> middlesOut:register(u0);
StructuredBuffer<Middle> middles:register(t1);
[numthreads(77,1,1)]
void strandMiddles(uint3 id:SV_DispatchThreadID){middlesOut[id.y*385+id.x]=middle(id.x,id.y);}
VOut strands(uint id:SV_VertexID,uint layer:SV_InstanceID){
    VOut o;
    Middle m=middles[layer*385+(id>>1)];
    float offset=(id&1)*2.-1.;
    float2 p=m.p+m.across*offset*m.width;
    o.pos=float4(p*float2(9./14.,-1),0,1);
    o.energy=float4(m.energy,0);
    o.shape=float2(offset,0);
    return o;
}
float4 shine(VOut i):SV_TARGET{
    float d=abs(i.shape.x);
    float profile=exp2(-4.75*d*d)*(1-d*d);
    return float4(i.energy.xyz*profile,1.);
}
float4 plane(uint id:SV_VertexID):SV_POSITION{
    return float4((id==2?3.:-1.),(id==1?3.:-1.),0,1);
}
Texture2D<float4> tex:register(t0);
SamplerState linearSampler:register(s0);
float3 palette(float level,float hue,float warmth){
    float3 g=lerp(float3(.053,.945,1.04),float3(.20,.47,1.16),smoothstep(.03,.68,hue));
    g=lerp(g,float3(.677,.272,1.065),smoothstep(.49,1.,hue));
    float ramp=smoothstep(.0,.56,hue),rim=smoothstep(.46,1.,hue);
    if(style==3)g=lerp(lerp(float3(.34,1.18,.64),float3(.04,.94,.93),ramp),float3(.11,.32,1.2),rim);
    if(style==4)g=lerp(lerp(float3(.14,.99,1.18),float3(.58,.3,1.2),ramp),float3(1.24,.17,.69),rim);
    if(style==5)g=lerp(lerp(float3(.48,.77,1.3),float3(.105,.29,1.09),ramp),float3(.84,.315,1.26),rim);
    if(style==6)g=lerp(lerp(float3(1.23,.66,.24),float3(1.17,.165,.54),ramp),float3(.52,.2,1.18),rim);
    if(style==7)g=lerp(lerp(float3(1.08,.56,1.24),float3(.59,.21,1.27),ramp),float3(.12,.72,1.2),rim);
    if(style==8)g=lerp(lerp(float3(.89,1.08,1.12),float3(.21,.86,1.18),ramp),float3(.24,.48,1.25),rim);
    if(style==9)g=lerp(lerp(float3(1.25,1.1,.27),float3(.65,1.11,.08),ramp),float3(.04,.83,.31),rim);
    if(style==10)g=lerp(lerp(float3(1.23,.86,.91),float3(1.15,.32,.58),ramp),float3(.86,.1,.42),rim);
    if(style==11)g=lerp(lerp(float3(1.29,.94,.34),float3(1.27,.39,.06),ramp),float3(.95,.054,.08),rim);
    if(style==12)g=lerp(lerp(float3(.73,1.2,.84),float3(.07,.98,.54),ramp),float3(.03,.49,.38),rim);
    if(style==13)g=lerp(lerp(float3(1.16,1.07,.94),float3(.91,.96,1.09),ramp),float3(.52,.59,.83),rim);
    if(style==14)g=lerp(lerp(float3(.38,.92,1.3),float3(.15,.38,1.24),ramp),float3(.22,.12,.98),rim);
    g=lerp(g,float3(.16,1.15,.75),.42*listening*(.42+amplitude*.58));
    g=lerp(g,float3(.85,.38,1.16),.32*thinking);
    g=lerp(g,float3(.1,1.18,.79),saturate(style-14.0)*.84);
    g=lerp(g,float3(1.14,.63,.21),warmth);
    float v=1-exp(-level*1.35);
    return lerp(g*v,float3(.94,1.,1.),1-exp(-.108*level*level));
}
float4 composite(float4 position:SV_POSITION):SV_TARGET{
    float2 uv=position.xy/resolution;
    float2 p=(uv-.5)*float2(28./9.,2.);
    float2 quarter=.25/resolution;
    float3 edge=0;
    [unroll]for(int i=0;i<4;i++){
        float2 sign2=float2((i&1)?1:-1,(i&2)?1:-1);
        edge+=.25*tex.SampleLevel(linearSampler,uv+quarter*sign2,samples-1).rgb;
    }
    float3 glow=tex.SampleLevel(linearSampler,uv,samples+1.07).rgb;
    float3 mist=tex.SampleLevel(linearSampler,uv,samples+2.67).rgb;
    float3 soft=tex.SampleLevel(linearSampler,uv,samples+4.32).rgb;
    float r=length(p);
    float density=saturate((.83-r)*3.05);
    float shell=1-exp(-6.3*(edge.y*.26+glow.y*.49+mist.y*.25));
    float body=max(smoothstep(.68,.48,r),shell*.82);
    if(design>0)body=shell*.86;
    float hue=style==1?.11:smoothstep(-.39,.46,p.y+.48*p.x+.045*sin(t*1.09)-listening*.11);
    if(design>0 && style!=1)hue=smoothstep(-.56,.56,p.y+.45*p.x+.115*sin(t+5*r));
    float warmth=style==2?1:review;
    float flux=max(edge.r,0)*1.56+glow.r*.54+mist.r*.38+soft.r*.29;
    float orbits=edge.b+.46*glow.b+.19*mist.b;
    float3 rgb=palette((flux+orbits)*(1+.29*amplitude+.115*speaking),hue,warmth);
    rgb+=body*lerp(float3(.012,.068,.12),float3(.058,.018,.125),hue);
    float2 satellite=ring(t*.53+2.85,0);
    float dist=length(p-satellite);
    float l=exp(-dist*dist*315)+.56*exp(-dist*dist*1500);
    float dotShape=1-smoothstep(.012,.021+saturate(floating)*.009,dist);
    float3 sun=float3(1,.44,.12)*l+dotShape*float3(1,.89,.55);
    rgb=rgb*(1-.68*dotShape)+sun;
    float alpha=body*.968+(1-body)*saturate((edge.r+edge.b)*2.65+(glow.r+glow.b)*.49+mist.r*.3+soft.r*.3);
    alpha=max(alpha,saturate(dotShape+l));
    if(dust>.5){
        float2 k=rotate2(p,.05*t)*float2(19,19);
        float2 n=floor(k);
        float2 rnd=frac(sin(float2(dot(n,float2(3.43,61.6)),dot(n,float2(31.3,1.01))))*4351.5);
        float d=length(frac(k)-(.13+.74*rnd));
        float spark=exp(-d*d*120)*smoothstep(.84,1.,rnd.x)*(.3+.22*sin(t*.86+19*rnd.y))*smoothstep(.51,.7,r)*(1-smoothstep(.71,1.28,r));
        rgb+=spark*float3(.37,.79,1);alpha+=spark;
    }
    if(held>.001){
        float2 drift=float2(dx,dy);
        float swell=length(p+drift*.075);
        float corona=exp(-abs(swell-.72-.035*sin(4*t))*20)*.18;
        rgb+=held*corona*float3(.09,.65,1.);
        [loop] for(int j=0;j<15;j++){
            float cycle=frac(.61803*j+t*(.42+.036*(j%6)));
            float phase=j*2.39996+t*.48+cycle*.6;
            float2 direction=float2(cos(phase),sin(phase));
            float2 center=direction*float2(1.28,.86)*(.49+.56*cycle)-drift*(.05+.29*cycle);
            float size=(.022+.017*(j%4))*sin(cycle*3.14159)*held;
            float2 q=(p-center)/max(.002,size);
            float d=length(q);
            if(d<2.4){
                float rim=exp(-abs(d-.92)*9.);
                float pearl=exp(-dot(q+float2(.32,.44),q+float2(.32,.44))*15);
                float glowBubble=exp(-d*d*.9);
                float3 color=lerp(float3(.09,.95,1.15),float3(.87,.29,1.14),.5+.5*direction.y);
                rgb+=sin(3.14159*cycle)*held*(color*(rim*.99+glowBubble*.2)+float3(.77,1,1)*pearl);
            }
        }
    }
    float window=smoothstep(.0,.19,1.-abs(p.y))*smoothstep(.0,.21,1.55-abs(p.x));
    alpha=saturate(max(alpha,max(rgb.r,max(rgb.g,rgb.b))))*window;
    float3 ink=0; // The window is solid black.
    if(heat>0){
        float energy=max(rgb.r,max(rgb.g,rgb.b));
        float ember=smoothstep(.54,1.36,energy);
        float3 crimson=float3(energy*1.13,energy*.022+.31*ember,energy*.064+.11*ember);
        rgb=lerp(rgb,crimson,heat);
        ink=lerp(ink,float3(9,2,4)/255.,heat);
    }
    rgb=min(saturate(rgb)*window,alpha.xxx);
    if(abs(floating)<.5)return float4(rgb+ink*(1-alpha),1.);
    // A transparent desktop surface has no dark base. Match coverage to emitted
    // light instead of painting the unlit parts of the shell as gray ink.
    float bright=max(rgb.r,max(rgb.g,rgb.b));
    float glass=saturate(1.-heat);
    if(style==13){
        float3 opal=lerp(float3(.64,.84,1.),float3(1.,.58,.88),smoothstep(.08,.63,hue));
        opal=lerp(opal,float3(.58,.39,1.),smoothstep(.60,1.,hue));
        float wash=glass*(1.-smoothstep(.31,.99,bright))*(1.-dotShape);
        rgb=lerp(rgb,opal*bright, wash*.87);
    }
    alpha=lerp(alpha,max(rgb.r,max(rgb.g,rgb.b)),glass);
    return float4(min(rgb,alpha.xxx),alpha);
}


