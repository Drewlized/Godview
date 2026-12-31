// GODVIEW's openings on the graphics card. Every picture is only a function of the
// time T in seconds, so slow computers skip pictures and never slow down.
// Positions: the middle of the main display is 0,0, up is +y, and its height is 2.
#pragma warning(disable:3571) // Every pow here starts from zero or more, or squares.
cbuffer View:register(b0){
 float2 R;float2 P0;      // Size in pixels. Position of the first pixel,
 float2 Pk;float T,snap;  // and the step to the next. The time, and the moment of the hit.
 float bk,air,wt,first;   // The way back begins. How see-through. The name appears. First step of the glow.
 float4 land;             // Where the picture flies to, its size, and the edge that is kept.
 float2 fade;float rays,DENS;
 float WIDE,sideX;int MODE;float logoLod; // More than one display. Middle of the side displays. Which threads.
 float2 px,sp;
 float wordLod,share;float2 spare; // How sharp the name is, and the part of the full sharpness that was drawn.
 float4 orb;                // Where it all ends: the middle and the radius of the bar's circle. Then the moment the glass is whole again.
 float4 from;float2 fromR;  // The display a picture of the screen comes from: its first pixel, its step and its size.
 float cover,spare2;        // How much that picture covers.
 float3 tint;float jump;    // The circle's main color, next to the normal one. When the picture shrinks to a spark.
};
Texture2D source:register(t0);Texture2D glow:register(t1);Texture2D logo:register(t2);Texture2D name:register(t3);Texture2D desk:register(t5);
SamplerState linearClamp:register(s0);
#define KK (2/Pk.x)
#define TAU 6.2831853
float modulo(float a,float b){return a-b*floor(a/b);}

float h11(float p){p=frac(p*.1031);p*=p+33.33;p*=p+p;return frac(p);}
float h21(float2 p){float3 q=frac(((float3)(p.xyx))*.1031);q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);}
float h31(float3 p){p=frac(p*.1031);p+=dot(p,p.zyx+31.32);return frac((p.x+p.y)*p.z);}
float2 h22(float2 p){float3 q=frac(((float3)(p.xyx))*float3(.1031,.1030,.0973));q+=dot(q,q.yzx+33.33);return frac((q.xx+q.yz)*q.zy);}
float n3(float3 x){float3 i=floor(x),f=frac(x);f=f*f*(3.0-2.0*f);
 return lerp(lerp(lerp(h31(i),h31(i+float3(1,0,0)),f.x),lerp(h31(i+float3(0,1,0)),h31(i+float3(1,1,0)),f.x),f.y),
 lerp(lerp(h31(i+float3(0,0,1)),h31(i+float3(1,0,1)),f.x),lerp(h31(i+float3(0,1,1)),h31(i+float3(1,1,1)),f.x),f.y),f.z);}
float fbm(float3 p){float a=.5,s=0.0;for(int i=0;i<6;i++){s+=a*n3(p);p=p*2.03+7.1;a*=.5;}return s;}
float fbm3(float3 p){float a=.5,s=0.0;for(int i=0;i<3;i++){s+=a*n3(p);p=p*2.03+7.1;a*=.5;}return s/.875;}
float2 turn(float a,float2 v){float c=cos(a),s=sin(a);return float2(c*v.x+s*v.y,c*v.y-s*v.x);}
float ss(float a,float b,float x){x=saturate((x-a)/(b-a));return x*x*(3-2*x);}
float ease(float a,float b,float x){x=clamp((x-a)/(b-a),0.0,1.0);return x*x*x*(x*(x*6.0-15.0)+10.0);}
float after(float t){return max(0.0,T-t);}
// a hit that jumps up at once and dies away
float hit(float t,float k){return T<t?0.0:exp(-(T-t)*k);}
float3 stars(float2 p,float dens){float3 c=((float3)(0));for(int l=0;l<3;l++){float s=float(l);float2 q=p*(9.0+s*11.0)+s*17.3;float2 i=floor(q),f=frac(q)-.5;float2 r=h22(i)-.5;float b=h21(i+4.7);
 float d=length(f-r*.7);float w=step(1.0-dens,b);c+=w*(exp(-d*d*900.0)*1.6+exp(-d*d*90.0)*.08)*lerp(float3(.6,.8,1.0),float3(1.0,.85,.7),h21(i+9.0))*(.5+.5*sin(T*2.0+b*80.0));}return c;}

struct Full{float4 at:SV_Position;};
Full screen(uint n:SV_VertexID){Full o;float2 p=float2((n<<1)&2,n&2);o.at=float4(p*float2(2,-2)+float2(-1,1),0,1);return o;}

// --- The eye
static const float3 eyeCY=float3(.10,.86,1.0),eyeBL=float3(.10,.30,1.0),eyeVI=float3(.55,.24,1.0),eyeGO=float3(1.0,.50,.13);
float astro(float2 p,float k,float s){p=abs(p)+1e-4;return pow(pow(p.x,k)+pow(p.y,k),1.0/k)/s;}
float arc(float a,float n,float duty,float soft){float x=abs(frac(a/TAU*n)-.5)*2.0;return ss(duty+soft,duty-soft,x);}
float band(float r,float c,float w,float px){return ss(w+px,w-px,abs(r-c));}
float4 eye(Full i0):SV_Target{
 float4 at=i0.at;float2 p=(P0+at.xy*Pk);float px=2.2/KK;
 float on=step(snap,T), post=after(snap);
 float charge=ss(1.15,snap-.35,T), hush=ss(snap-.36,snap-.06,T)*(1.0-on);
 // camera: slow push, a dip inward before the hit, a kick after it
 float zoom=1.0+.10*ease(.8,snap,T)-.07*hush+.13*hit(snap,5.0)+.03*post-.115*ease(snap,snap+.55,T);
 p/=zoom; p+=.016*hit(snap,7.0)*float2(sin(T*91.0),cos(T*77.0));
 float2 look=float2(.05*sin(T*1.1)-.30*(1.0-ease(1.25,1.65,T))*ss(.9,1.1,T)*ss(1.6,1.2,T),.02*sin(T*.9))*(1.0-on*.6);
 float2 e=p-look*.45; float r=length(e),a=atan2(e.y,e.x);
 float power=lerp(.10+.34*charge,1.0,on)*(1.0-.72*hush)*(1.0+.9*hit(snap,3.2));
 float3 col=((float3)(0));
 // --- the bowl of the iris: light threads marched through real depth
 float Ri=.52;
 float spin=charge*charge*5.2*(1.0-on)+on*.10*exp(-post*5.0)*sin(post*42.0);
 if(r<Ri*1.02){
  float3 acc=((float3)(0));const int N=22;float jit=h21(at.xy+frac(T)*91.0);
  for(int i=0;i<N;i++){
   float z=(float(i)+jit)/float(N);
   float2 q=e*(1.0+z*.30)+look*z*.8; float rr=length(q)/Ri; if(rr>1.05)continue;
   float bowl=.92*(1.0-rr*rr)+.05; float w=exp(-pow((z-bowl)*4.6,2.0));
   float aa=atan2(q.y,q.x)+(1.0-rr)*(.55+spin*.35)+spin*.35+z*.4; float2 d=float2(cos(aa),sin(aa));
   float n1=n3(float3(d*15.0,rr*2.3+z*2.0)),n2=n3(float3(d*38.0,rr*3.4-z*3.0+4.0));
   float f=pow(1.0-abs(2.0*n1-1.0),7.0)+.75*pow(1.0-abs(2.0*n2-1.0),9.0);
   float cell=pow(1.0-abs(2.0*n3(float3(q*13.0,z*4.0+T*.25))-1.0),5.0)*.35;
   float flow=.6+.7*pow(.5+.5*sin(rr*17.0-T*(4.0+6.0*on)+n1*7.0),3.0);
   float3 c=lerp(lerp(float3(.55,1.0,1.0),eyeCY,ss(.25,.5,rr)),lerp(eyeBL,eyeVI,ss(.7,1.0,rr)),ss(.42,.86,rr));
   c=lerp(c,eyeGO*1.5,on*ss(.50,.34,rr)*.8);
   acc+=c*(f+cell)*w*flow*ss(1.03,.9,rr);
  }
  col+=pow(acc/float(N)*4.3,((float3)(1.35)))*lerp(1.25,.95,on)*power;
  col*=lerp(.35,1.0,ss(0.0,.22,r));
 }
 // --- pupil: a round pupil that snaps into the star of the GODVIEW logo
 float open=lerp(lerp(.27,.125,ease(1.3,1.75,T)),.205,on); open*=1.0-.35*hush;
 float over=on*exp(-post*9.0)*cos(post*38.0);
 float k=lerp(2.0,.60,on*(1.0-.25*over)); float sz=open*(on>.5?(1.62+.35*over):1.0);
 float2 s=turn(-.9*over*on,e); float A=astro(s,k,sz);
 float edge=(A-1.0)*sz*(on>.5?.42:1.0);
 col*=ss(-.004,.02,edge);
 col+=lerp(eyeCY*.5,eyeGO*2.6+((float3)(.5)),on)*(exp(-abs(edge)*lerp(80.0,150.0,on))+on*step(0.0,edge)*exp(-edge*26.0)*.24)*power*1.5;
 if(A<1.0){float c=length(s);col+=on*(float3(1.0,.93,.8)*exp(-c*46.0)*2.6+eyeGO*exp(-c*15.0)*.35);}
 // limbal ring
 col*=1.0-.85*band(r,Ri*.985,.018,.012);
 // --- machined rings
 float m1=spin*1.7+T*.12*(1.0-on),m2=-spin*1.1+.6,m3=spin*.8;
 float lit=.35+.65*pow(.5+.5*cos(a-2.2),2.0);
 float steel=band(r,.592,.046,px)*(1.0-.0);
 col=lerp(col,float3(.012,.020,.036)+float3(.16,.22,.30)*lit*.32*(.6+.4*sin((r-.546)*210.0)),steel*.96*ss(.55,.9,T));
 float tick=band(r,.594,.014,px)*arc(a+m1,72.0,.42,.12);
 float lamp=.10+.9*max(on,ss(0.0,1.0,charge*1.25-frac(a/TAU+.25)));
 col+=tick*lerp(eyeCY,float3(.8,1.0,1.0),on*.5)*lamp*(.35+1.5*power);
 col+=band(r,.548,.0022,px)*eyeCY*(.25+power*1.4);
 float seg=arc(a+m2,3.0,.62,.012)*band(r,.668,.010,px);
 col+=seg*lerp(eyeBL*.8+.1,float3(.65,.95,1.0),on)*(.3+1.3*power);
 col+=arc(a+m2+1.05,3.0,.17,.012)*band(r,.668,.017,px)*eyeGO*(.25+1.7*power);
 col+=band(r,.735,.0016,px)*float3(.3,.7,1.0)*(.12+.6*power)*arc(a+m3,2.0,.80,.02);
 col+=band(r,.800,.010,px)*arc(a-m3*.6,180.0,.16,.10)*eyeCY*(.08+.42*power);
 // aura of fine threads outside the rings
 float2 d=float2(cos(a),sin(a));
 float au=pow(1.0-abs(2.0*n3(float3(d*22.0,r*1.15-T*(.3+on*.9)))-1.0),9.0)*exp(-max(0.0,r-.62)*lerp(9.0,3.0,on))*step(.62,r);
 col+=au*lerp(eyeBL,lerp(eyeCY,eyeVI,ss(.7,1.5,r)),on)*power*.75;
 // the orbiting sun from GODVIEW's circle: races round, then locks
 float sa=lerp(-spin*2.3-1.2,.72,on)+over*.12; float2 sp=.735*float2(cos(sa),sin(sa)); float sd=length(e-sp);
 float sv=ss(1.2,1.6,T);
 col+=sv*(eyeGO*exp(-sd*sd*900.0)*5.0+float3(1.0,.9,.7)*exp(-sd*sd*9000.0)*8.0+eyeGO*.10*exp(-sd*9.0))*(.6+.6*on);
 {float b=modulo(sa*(-1.0)+a,TAU);col+=sv*(1.0-on)*band(r,.735,.004,px)*eyeGO*exp(-b*2.2)*2.4*charge;}
 // --- glass over the eye
 if(r<.546){
  float g=r/.546; float nz=sqrt(max(0.0,1.0-g*g)); float3 n=float3(e/.546,nz);
  float2 w=n.xy-float2(-.34,.44); w=turn(.62,w); w.y+=w.x*w.x*.7;
  float win=ss(.23,.20,abs(w.x))*ss(.095,.075,abs(w.y))*(.35+.65*ss(-.09,.09,w.y))*(1.0-.75*band(w.x,.02,.012,.006));
  col+=win*float3(.75,.9,1.0)*(.20+.12*on);
  float low=pow(max(0.0,dot(normalize(n.xy+1e-4),normalize(float2(.55,-.8)))),6.0)*ss(.72,.93,g)*ss(1.0,.95,g);
  col+=low*lerp(eyeBL,eyeCY,.6)*(.14+.34*power);
  col+=pow(g,9.0)*float3(.05,.20,.42)*(.2+.22*power);
 }
 // --- lids
 float slit=ss(.18,.75,T);
 float h=.012*slit+.70*ease(.78,1.28,T)*(1.0-.35*ss(1.45,1.52,T)*ss(1.66,1.56,T))-.10*hush+2.6*on*(1.0-exp(-post*7.0));
 float W=lerp(.15,1.42,ease(.2,.85,T))+on*post*3.0; float u=clamp(1.0-pow(abs(p.x)/W,2.0),0.0,1.0);
 float up=h*pow(u,.72)*1.06,lo=h*pow(u,.9)*.82; float dl=min(up-p.y,p.y+lo);
 float shade=ss(0.0,.05,dl)*lerp(.12,1.0,ss(0.0,.34,up-p.y));
 // threads of light that run from the corners to the iris
 {float ax=abs(p.x);float cv=p.y/max(up+.02,.02);float w=pow(1.0-abs(2.0*n3(float3(cv*13.0,ax*1.6-T*.5,step(0.0,p.x)*7.0))-1.0),8.0);
  col+=(1.0-on)*w*ss(.60,.80,r)*ss(1.42,.75,ax)*lerp(eyeBL,lerp(eyeCY,eyeVI,step(0.0,p.x)*.7),.6)*.34*(.5+power);}
 col*=lerp(shade,1.0,on*ss(0.0,.12,post));
 float od=max(0.0,-dl);float lean=p.x*(1.0+od*1.9);
 float lash=pow(1.0-abs(2.0*n3(float3(lean*19.0,od*2.2-T*.9,step(0.0,p.y)*5.0))-1.0),7.0)+.6*pow(1.0-abs(2.0*n3(float3(lean*47.0,od*3.0-T*1.4,3.0))-1.0),9.0);
 float rim=(exp(-abs(dl)*lerp(230.0,170.0,ss(.5,1.2,h)))+exp(-max(0.0,dl)*24.0)*step(0.0,dl)*.18)*ss(0.0,.10,u)*(.35+.65*ss(-.2,.5,sin(p.x*3.1+p.y*2.0+.9)));
 float halo=(lash*exp(-od*7.5)*1.5+exp(-od*16.0)*.25)*step(dl,0.0)*ss(0.0,.4,u);
 float lidOn=slit*(1.0-on*ss(0.0,.25,post));
 col+=lidOn*(rim*lerp(float3(.75,.97,1.0),eyeCY,ss(.1,.5,h))*2.6*(.45+.55*u)+halo*lerp(eyeCY,eyeVI,.5+.5*sin(p.x*2.0))*.42);
 col+=slit*ss(1.15,.7,T)*float3(.5,.9,1.0)*exp(-abs(p.y)*160.0)*exp(-abs(p.x)*1.4)*2.2;
 // --- the hit: flat streak of light and a ring running outward
 float hh=hit(snap,5.5);
 col+=on*hh*(exp(-abs(p.y)*150.0)*exp(-abs(p.x)*.8)*float3(.75,.95,1.0)*7.0+exp(-abs(p.y)*26.0)*exp(-abs(p.x)*1.3)*eyeCY*1.1);
 for(int i=0;i<2;i++){float rr=.55+post*(3.6-1.5*float(i));float q=length(p)-rr;col+=on*exp(-post*(4.0+float(i)))*(exp(-q*q*7000.0)*2.2+exp(-abs(q)*22.0)*step(q,0.0)*.22)*lerp(eyeCY,eyeGO,float(i)*.8);}
 col+=on*exp(-post*13.0)*float3(.35,.8,1.0)*exp(-r*2.2)*.8;
 // dust in the light
 col+=stars(p*.8+float2(T*.02,0.0),.12)*.35*(.2+power)*step(.8,r);
 return float4(max(col,0.0),1);
}

// --- The eclipse behind its threads
static const float3 eclCY=float3(.10,.86,1.0),eclBL=float3(.08,.28,1.0),eclVI=float3(.52,.24,1.0);
float4 eclipse(Full i0):SV_Target{
 float4 at=i0.at;float2 p=(P0+at.xy*Pk);float on=step(snap,T),post=after(snap),gone=ss(bk,bk+.5,T);
 p+=.014*hit(snap,7.0)*float2(sin(T*91.0),cos(T*77.0));p/=1.0+.10*hit(snap,5.0);
 float grow=ease(-.2,.5,T)*(1.0+.17*(1.0-ss(2.05,2.6,T))),Rp=.50*grow+.0001;float r=length(p),x=r/Rp;float2 d=p/max(r,1e-4);
 float tight=ss(snap-.6,snap-.05,T)*(1.0-on);
 float3 c=stars(p*.7+float2(0.0,T*.01),.13)*.5*ss(.1,.8,T);
 float n=fbm3(float3(p*1.3,T*.12)),m=fbm3(float3(p*2.6-T*.05,4.0));c+=lerp(eclBL,eclVI,n)*pow(n*m*1.9,2.2)*exp(-r*1.0)*(.14+.25*on);
 float cor=ss(2.2,2.7,T)*.20*(1.0-.6*tight)+on*(.60+.75*exp(-post*3.0));
 float rr=max(r,.5),lr=log(rr/.5);
 float w1=n3(float3(d*3.2,lr*1.1-T*.12)),w2=n3(float3(d*(9.0+3.0*w1),lr*1.6-T*.25+3.0)),w3=n3(float3(d*34.0,lr*2.2-T*.5+9.0));
 float st=pow(w1,1.6)*1.3*(.35+pow(1.0-abs(2.0*w2-1.0),3.0))+.55*pow(1.0-abs(2.0*w3-1.0),6.0)*w1;
 float cc=pow(rr/.5,-4.2+1.0*d.y*d.y)*st*2.0+pow(rr/.5,-11.0)*.5;
 float3 hue=lerp(float3(.80,.96,1.0),lerp(eclCY,eclVI,ss(.40,1.2,lr+w1*.6)),ss(.05,.55,lr));
 c+=cor*cc*hue*(1.0-gone)*ss(.99,1.02,x);
 // light bent around the edge of the circle
 float ed=(r-Rp)*1.0;c+=ss(1.75,2.3,T)*(1.0-gone)*(exp(-abs(ed)*130.0)*float3(.8,.97,1.0)*(.7+1.6*tight+.8*on)+exp(-max(ed,0.0)*16.0)*eclCY*.16*(1.0+2.0*tight));
 float hole=ss(1.004,.985,x);c*=1.0-hole*(1.0-gone);
 // the star of the logo
 float2 q=abs(p)/.5+1e-4;float A=pow(pow(q.x,.58)+pow(q.y,.58),1.0/.58),so=on*(1.0-exp(-post*14.0))*(1.0-gone)*(1.0+.25*exp(-post*7.0)*cos(post*26.0));
 c+=(ss(.62*so,.55*so,A)*lerp(float3(.93,1.0,1.0),eclCY,ss(.05,.62,length(q)))*1.7*step(.01,so)+exp(-A*4.4)*lerp(eclCY,eclVI,.35)*.55*so);
 c+=(1.0-on)*exp(-r*r*900.0)*tight*float3(.8,1.0,1.0)*3.0;
 for(int i=0;i<2;i++){float g=r-(.5+post*(3.6-1.4*float(i)));c+=on*exp(-post*(4.2+float(i)))*(exp(-g*g*6000.0)*2.4+exp(-abs(g)*18.0)*step(g,0.0)*.35)*lerp(eclCY,eclVI,float(i)*.8);}
 c+=on*exp(-post*6.0)*exp(-abs(p.y)*150.0)*exp(-abs(p.x)*.9)*float3(.75,.95,1.0)*4.0;
 c+=on*exp(-post*13.0)*float3(.4,.8,1.0)*exp(-r*2.0)*.7;
 return float4(max(c,0.0)*(1.0-air),1);}

// --- The glass: the picture of the real screen in pieces, over the finished picture
struct Piece{float4 at:SV_Position;float2 wp:TEXCOORD0;float3 N:TEXCOORD1;float3 more:TEXCOORD2;nointerpolation float3 rr:TEXCOORD3;}; // more: to the edge, from the middle, how much it flies
Piece shard(float4 A:CORNER,float4 B:PIECE){Piece o; // corner, middle | two random numbers, distance to the edge
 float cls=orb.w;float2 m=A.zw;float d=length(m);float2 dir=m/max(d,.05);
 float go=T-snap-d*.055-B.x*.05,ho=(cls-T-.30*B.y-.05*length(m-orb.xy))*1.25;float f=max(0.0,min(go,ho));if(T>snap+1.6&&T<bk)f=3.0;
 float h1=ss(.45,.47,T)*ss(.42,.1,d),h2=ss(1.0,1.02,T)*ss(1.05,.3,d),til=(h1*.5+h2)*step(T,snap+d*.055+.1);
 float3 ax=normalize(float3(B.x-.5,B.y-.5,.35*(B.x+B.y-1.0))+((float3)(.01)));float an=f*(2.2+5.0*B.y)*(B.x>.5?1.0:-1.0)+til*.035*(B.x-.5)*2.0;
 float3 q=float3(A.xy-m,0.0);float c=cos(an),s=sin(an);q=q*c+cross(ax,q)*s+ax*dot(ax,q)*(1.0-c);
 o.N=ax*ax.z*(1.0-c)+float3(0,0,1)*c+cross(ax,float3(0,0,1))*s;
 float3 P=float3(m,0.0)+q;P.xy+=dir*f*(1.1+1.6*B.x)*(1.0+.8*exp(-d*2.0));P.z+=f*(1.5+2.2*B.y)*(.6+.5*exp(-d));P.y-=2.3*f*f-.25*f;
 if(an==0.0)P=float3(A.xy,0.0); // At rest every corner is exactly where it was.
 float z=3.0-P.z,w=max(z,.05)/3.0;float2 sh=.012*(hit(.45,14.0)+hit(1.0,10.0)*1.6)*float2(sin(T*120.0),cos(T*97.0));
 float2 at=((P.xy+sh)-P0*w)/Pk/R; // The middle of the main display is the middle of the view, on every display.
 o.at=float4((at*2.0-w)*float2(1,-1),0.0,w);if(z<.12||f>=2.9)o.at=float4(9.0,9.0,9.0,1.0);
 o.wp=A.xy;o.more=float3(B.z,d,ss(0.0,.10,f));o.rr=float3(B.xy,til);return o;}
float4 glass(Piece i):SV_Target{
 float cls=orb.w,edge=i.more.x,dist=i.more.y,fly=i.more.z;float3 rr=i.rr;float2 wp=i.wp;
 float2 uv=(wp-from.xy)/from.zw/fromR;clip(float4(uv,1.0-uv)); // Only what this display showed.
 float ck=max(max(ss(.44,.47,T)*.40,ss(.99,1.03,T)*1.05),ss(snap-.03,snap,T)*20.0);float has=step(dist+.10*(rr.x-.5),ck)*step(.001,ck);
 float heal=1.0-ss(cls-.30,cls+.12,T);if(T>bk)has=1.0;
 float2 off=(i.N.xy*.02+(rr.xy-.5)*.022*rr.z)*(1.0+fly);float3 c=desk.Sample(linearClamp,uv+off*has*step(.0001,fly+abs(rr.z))).rgb;
 float3 n=normalize(i.N);c*=1.0+(rr.x-.5)*.16*has*(1.0-smoothstep(cls-.25,cls+.05,T)*step(bk,T));if(n.z<0.0)c=c*.35+float3(.02,.05,.09);
 float3 L1=normalize(float3(-.35,.6,.8)),L3=normalize(float3(.7,-.2,.6));
 float sp1=pow(max(reflect(-L1,n).z,0.0),26.0),sp2=pow(max(reflect(-L3,n).z,0.0),16.0);
 c=lerp(c,c*(.55+.55*abs(n.z)),fly);c+=fly*(sp1*float3(.75,.97,1.0)*.75+sp2*float3(.45,.25,1.0)*.5+pow(1.0-min(abs(n.z),1.0),3.0)*float3(.12,.40,.62));
 float w=max(1.15*Pk.x,.0019),e=edge-w*.35;float thick=.35+.65*n3(float3(wp*7.0,3.0));float rimLine=ss(w,0.0,e)*thick,soft=exp(-max(edge,0.0)*70.0)*thick;
 float hot=hit(.45,3.0)+hit(1.0,2.2)+hit(snap,3.0);float near=T>bk?exp(-pow(length(wp-orb.xy),2.0)*1.4)*ss(bk+.3,cls-.2,T)*1.6+.35:0.0;
 float3 lc=lerp(float3(.80,.97,1.0),lerp(float3(.2,.85,1.0),float3(.6,.4,1.0),rr.x),.45);
 c+=has*heal*(rimLine*lc*(.30+.75*hot+near)+soft*lc*(.035+.22*hot+near*.35));
 float r0=length(wp);c+=float3(.75,.95,1.0)*exp(-r0*r0*160.0)*(hit(.45,8.0)+hit(1.0,7.0))*1.2;
 float od=T-cls+.12;if(od>0.0){float3 end=pow(tint,1.0/2.2);float r=length(wp-orb.xy)/orb.z;c+=float3(.3,.85,1.0)*end*exp(-r*r*.8)*exp(-od*7.0)*.9;float g=r-1.0-od*9.0;c+=float3(.35,.9,1.0)*end*exp(-g*g*8.0)*exp(-od*5.0)*.8;}
 return float4(clamp(c,0.0,1.0)*cover,cover);}
// the screen as it was, while every piece is in its place
float4 still(Full i0):SV_Target{return float4(desk.SampleLevel(linearClamp,i0.at.xy/R,0).rgb*cover,cover);}

// --- The threads. Every line of light is one instance of the same rules at two moments.
// which opening; when the way back begins

static const float t0=.9,t1=1.95;
static const float3 thcy=float3(.12,.86,1.0),thbl=float3(.12,.34,1.0),thvi=float3(.56,.26,1.0),thgo=float3(1.0,.52,.16);
float beside(float a,float b){return b+TAU*floor((a-b)/TAU+.5);} // b turned to lie next to a
float3 surf(float a,float h,float t){float s=sin(a),c=cos(a),u=cos(h),v=sin(h);
 float swell=sin(3.0*a+v*3.46+t*.62)+.43*cos(5.0*a-v*7.0+t*2.25)+.22*sin(8.0*a+v*4.0-t);
 float y=v+u*u*.166*sin(2.0*a-1.07*t+1.58*h)+.067*u*sin(4.0*a+t+3.0*h);
 float3 p=float3(u*c,y,u*s)*(1.0+swell*u*.085);p.yz=turn(.23*sin(.75*t)+.17,p.yz);p.xy=turn(-.31,p.xy);return p*.74;}
// the turning spiral, as angle and radius
float2 spiral(float t,float4 r){float ar=.16+1.55*pow(r.y,1.25);float arm=floor(r.x*3.0)*TAU/3.0+(frac(r.x*3.0)-.5)*(.9-.3*r.y);return float2(arm+2.9*log(ar+.12)-t*(2.0/(.35+ar))*.75,ar);}
// a creature of light: a bell of ribs with long arms, swimming in pulses
void deep(float t,float tilt,float4 r,float4 r2,out float3 p,out float3 c,out float b){
 p=c=((float3)(0));b=0;float ph=t*3.6,pu=pow(.5+.5*sin(ph),2.0),kind=r2.z;
 if(kind<.50){ // the bell
  float rib=step(.30,r2.w),a=(rib>.5?floor(r.x*64.0)/64.0:r.x)*TAU,h=rib>.5?r.y:(floor(r.y*7.0)+1.0)/7.0;float lag=.5+.5*sin(ph-h*1.6);lag*=lag;
  float R0=.86*(1.0-.24*lag*h*h),th=h*1.75;float rad=R0*sin(th)*(1.0+.035*h*sin(a*16.0+t*3.0)),y=.62*cos(th)*(1.0+.22*lag)-.12*h*h*lag;
  p=float3(cos(a)*rad,y,sin(a)*rad);c=lerp(lerp(float3(.75,1.0,1.0),thcy,ss(.0,.35,h)),lerp(thbl,thvi,ss(.6,1.0,h)),ss(.35,.85,h));c=lerp(c,float3(1.0,.50,.80),ss(.93,1.0,h)*.8);
  b=(rib>.5?.55:.40)*(.55+.9*ss(.75,1.0,h)+.8*exp(-pow((h-frac(t*.9)*1.3)*7.0,2.0)))*(.55+.45*ss(-.8,.8,p.z));
 }else if(kind<.90){ // the arms
  float inner=step(.80,kind),n=inner>.5?6.0:44.0,j=floor(r.x*n),a=(j+.5)/n*TAU+inner*.3,q=r.y,len=inner>.5?1.25:(1.5+.9*h11(j+3.0));
  float R1=(inner>.5?.20:.80*(1.0-.20*pu)),fr=frac(r.x*n)-.5;float w=q*(inner>.5?.10:.20);
  float s1=sin(q*5.5-ph*1.0+j*1.7),s2=cos(q*4.3-ph*.8+j*2.3);
  float rr=R1*(1.0-.45*q)+w*s1+(inner>.5?fr*.22*(1.0-q)*(1.0+.6*sin(q*30.0+j+t*4.0)):fr*.012);
  p=float3(cos(a)*rr,-.02-q*len*(1.0+.10*pu)+(inner>.5?.05*sin(q*34.0+t*5.0)*fr:0.0),sin(a)*rr)+float3(s2*w*.7,0.0,s1*w*.5);
  c=inner>.5?lerp(float3(1.0,.62,.86),thvi,q):lerp(lerp(thvi,thcy,step(.5,h11(j))),thbl,q*.6);c=lerp(c,thgo*1.3,step(.90,q)*step(.6,h11(j+9.0))*(1.0-inner));
  b=(inner>.5?.42:.50)*(1.0-q*.75)*(.6+1.1*exp(-pow((q-frac(t*.9-.3)*1.3)*6.0,2.0)));
 }else{ // drifting sparks
  p=(r.xyz-.5)*float3(6.5*(1.0+WIDE),4.2,3.0);p.y=modulo(p.y+t*.12*(1.0+r2.x)+2.1,4.2)-2.1;p.x+=.12*sin(t+r.w*20.0);c=lerp(thcy,float3(.8,1.0,1.0),r2.y);b=.5*ss(2.1,1.75,abs(p.y));}
 if(kind<.90){p.xz=turn(t*.35,p.xz);p.yz=turn(tilt,p.yz);p.xy=turn(.16*sin(t*1.3),p.xy);}}
float speak(float t){float e=0.0;e+=exp(-pow((t-.55)*6.0,2.0))*.7;e+=exp(-pow((t-.92)*7.0,2.0));e+=exp(-pow((t-1.30)*5.0,2.0))*1.15;e+=exp(-pow((t-1.72)*6.5,2.0))*.85;return e;}
void place(float4 L,float t,float tail,float4 r,float4 r2,out float3 p,out float3 c,out float b){
 p=c=((float3)(0));b=0;float dl=(r.w-.5)*.30,isRing=step(.90,r2.w),rj=floor(r2.x*3.0);
 float2 sp=spiral(t,r);
 float3 B,c1,cs;float b1=1.0;
 c1=lerp(lerp(thbl,thcy,r2.y),thvi,step(.72,r2.x));c1=lerp(c1,thgo*1.5,step(.965,r2.z));cs=c1;
 if(MODE==0){
  // a tunnel of threads rushing past, pulled into the spiral
  float a=r.x*TAU,rad=.10+pow(r.y,.62)*2.7*(1.0+.8*WIDE),v=5.2+3.0*r2.x,z=modulo(r.z*13.0+t*v,13.0)-10.2,tw=a+z*.17+t*.35;
  float w=ease(t0-.25+dl,t0+.62+dl,t),ga=lerp(tw,beside(tw,sp.x),w),gr=lerp(rad,sp.y,w),gz=lerp(z,(r2.y-.5)*.16*exp(-sp.y)+.02*sin(sp.x*3.0+t*3.0),w);
  B=float3(cos(ga)*gr,sin(ga)*gr,gz);B.yz=turn(.62*w,B.yz);B.xy=turn(.32*w,B.xy);
 }else if(MODE==1){
  // threads fall around a black circle, flat at first, then the disc turns to face you
  float fall=ease(.1+r.w*.9,1.5+r.w*.9,t),R0=.60+4.0*r.y,R1=.535+.95*pow(r.y,2.6);
  float gr=lerp(R0,R1,fall);gr=lerp(gr,.520+.05*r2.y*r2.y,ss(snap-.55,snap-.08,t));
  float an=r.x*TAU+2.2*log(gr)-t*(1.5/pow(gr,1.5)+.3);
  B=float3(cos(an)*gr,sin(an)*gr,(r2.y-.5)*.05*gr);float ti=lerp(1.36,0.0,ease(1.35,2.45,t));B.yz=turn(ti,B.yz);B.xy=turn(-.30*ti,B.xy);
  c1=lerp(lerp(float3(.85,.98,1.0),thcy,ss(.53,.75,gr)),lerp(thbl,thvi,ss(1.3,2.4,gr)),ss(.75,1.4,gr));c1=lerp(c1,thgo*1.4,step(.955,r2.z));
  b1=lerp(1.0,.62,ss(1.0,2.2,t))*(1.0+.8*(-B.x)*ti*.5);
  // light from behind the circle bends over it
  float rb=length(B.xy);B.xy*=lerp(1.0,(rb+sqrt(rb*rb+1.45*ss(-.2,.75,-B.z)*min(ti*1.5,1.0)))*.5/max(rb,.001),1.0);
  b1*=1.0-.62*ss(snap-.55,snap-.1,t);
 }else if(MODE==2){
  // two streams rush in from both sides and climb around each other
  float sd=r.x<.5?-1.0:1.0,v=frac(r.z+t*.42*(.8+.4*r2.x)),y=v*4.4-2.2,co=ease(.55+dl,1.75+dl,t);
  float an=y*2.1-t*3.4+(sd>0.0?3.14159:0.0),tube=(.03+.20*(1.0-.5*co))*pow(r.y,1.1),q=r2.y*TAU+t*2.0;
  float rad=lerp(1.9,.46+.10*sin(y*2.0+t*2.0),co);
  float3 K=float3(cos(an)*rad,y,sin(an)*rad);float3 F=float3(sd*(3.6-4.8*v)*(1.0+.6*WIDE),sd*.55*sin(r.z*5.0+t*1.7)-sd*.28,sin(r.z*9.0+t*2.0)*.9);
  B=lerp(F,K,co)+float3(cos(q),sin(q*1.3),sin(q))*tube;B.xy=turn(.42,B.xy);
  c1=sd<0.0?lerp(thcy,float3(.7,1.0,1.0),r2.x*r2.x):lerp(thvi,float3(1.0,.62,1.0),r2.x*r2.x*.7);c1=lerp(c1,thgo*1.5,step(.975,r2.z));
  b1=(.45+.75*(1.0-r.y))*ss(0.0,.10,v)*ss(1.0,.86,v)*(.55+.55*ss(-.6,.6,B.z));
 }else if(MODE==4){
  // two galaxies, one on each side, circle each other and fall together
  float sd=r.x<.5?-1.0:1.0,lag=pow(r.y,1.5)*.38,f=ease(.75+lag,2.0+lag*.8,t),swing=2.9*f*f;
  float ar=.05+.95*pow(r.y,1.35),sp4=(frac(r.x*4.0)-.5)*2.0,dust=step(.66,r2.z),arm=floor(frac(r.x*2.0)*2.0)*3.14159+lerp(sp4*sp4*sp4*(1.25-.5*r.y)+(r2.w-.5)*.5,sp4*1.6,dust);
  float an=arm+sd*(2.6*log(ar+.10)-t*(1.5/(.25+ar)));float hz=(r2.y-.5)*.10*exp(-ar*2.0);
  float3 g=float3(cos(an)*ar,hz+.03*sin(an*2.0+t),sin(an)*ar)*(1.0-.25*f);
  g.yz=turn(sd<0.0?.72:-1.0,g.yz);g.xy=turn(sd*.45,g.xy);
  float X=lerp(sideX,.0,f);B=float3(sd*X*cos(swing),sd*(.16*sin(t*.9)*(1.0-f)+X*sin(swing)*.55),sd*X*sin(swing)*.35)+g;
  c1=sd<0.0?lerp(float3(.85,1.0,1.0),lerp(thcy,thbl,ss(.25,.9,r.y)),ss(.0,.28,r.y)):lerp(float3(1.0,.88,1.0),lerp(thvi,float3(.85,.22,.75),ss(.3,.95,r2.x)*.7),ss(.0,.28,r.y));
  c1=lerp(c1,thgo*1.6,step(.972,r2.z));b1=(.72-.3*r.y)*lerp(1.0,.55,dust)*ss(.0,.25,ar);
 }else if(MODE==7){
  // the creature comes up from below and turns to look at you
  float rise=ease(-.35,1.95,t),ti=lerp(-.22,1.50,ease(1.45,2.70,t));deep(t,ti,r,r2,B,c1,b1);
  if(r2.z<.90){B*=lerp(.62,1.12,rise);B+=float3(-.55*(1.0-rise)+.10*sin(t*2.0),lerp(-3.1,.22*(1.0-ease(1.6,2.6,t)),rise)+.10*sin(t*3.6-1.0)*(1.0-ease(2.0,2.7,t)),lerp(-1.2,0.0,rise));}
 }else if(MODE==5){
  // rings that tumble around each other and lock into one plane, one after the other
  float j=floor(r.y*8.0),q8=frac(r.y*8.0),tl=.95+j*.155,k=1.0-ease(tl-.75,tl,t),Rj=.30+.125*j;
  float ax=j*2.4,ph=(1.6+.35*j)*k*(1.0+.8*t),sg=modulo(j,2.0)<1.0?1.0:-1.0;
  float an=r.x*TAU,wd=(q8-.5),w3=step(.62,r2.x);
  float gap=modulo(j,3.0)<.5?step(.16,frac(an/TAU*3.0)):modulo(j,3.0)<1.5?step(.5,frac(an/TAU*72.0)):1.0;
  float rr=Rj+lerp(wd*.060,(step(0.0,wd)-.5)*.066,w3)+(r2.y-.5)*.004;
  float a2=an+sg*(t*(.35+.12*(8.0-j))+2.0*k);
  B=float3(cos(a2)*rr,sin(a2)*rr,(r2.z-.5)*.03);B.yz=turn(ph*cos(ax)+.9*k,B.yz);B.xz=turn(ph*sin(ax),B.xz);B*=1.0+.9*k*k;
  float fl=exp(-max(t-tl,0.0)*6.0)*step(tl,t);
  c1=lerp(lerp(thcy,thbl,j/8.0),thvi,ss(3.0,7.0,j));c1=lerp(c1,float3(.9,1.0,1.0),w3*.5);c1=lerp(c1,thgo*1.5,step(.98,r2.w)*step(.5,gap));c1=lerp(c1,((float3)(1.0)),fl*.6);
  b1=gap*(.62+.5*w3)*(1.0+2.2*fl)*ss(j*.05,.45+j*.05,t);
 }else{
  // rows of light that rise and fall with a voice; each row later becomes one strand of the circle
  float row=floor(r.y*92.0)/91.0,x=(r.x-.5)*6.2*(1.0+.9*WIDE);float z=lerp(-3.6,1.55,row),env=exp(-x*x/(1.0+2.0*WIDE)*(.75+.35*sin(row*9.0)));
  float amp=speak(t-(1.0-row)*.22);float wv=n3(float3(x*2.6+row*7.0,row*13.0,t*2.2))*.75+n3(float3(x*7.5,row*23.0,t*3.6))*.38;
  float hgt=env*wv*(.10+1.25*amp)*ss(.0,.5,t);
  B=float3(x,hgt-.62,z);B.yz=turn(-.20,B.yz);
  c1=lerp(lerp(thbl,thcy,ss(.02,.3,hgt)),lerp(thvi,float3(1.0,.9,1.0),ss(.6,1.0,hgt)),ss(.28,.66,hgt));
  b1=(.20+1.5*ss(.0,.5,hgt))*ss(3.1,1.6,abs(x)/(1.0+.9*WIDE));
 }
 // woven into GODVIEW's circle
 float strand=floor(r.y*92.0)/92.0,aa=(MODE==3&&t<snap?r.x*TAU:r.x*TAU)+t*.9*(.5+.5*r2.z);
 float3 D=surf(aa,(strand-.5)*3.05,t*1.6);
 D=lerp(D,float3((1.21-.10*rj)*cos(aa),(.25+rj*.05)*sin(aa),.7*sin(aa))*.80,isRing);D.xy=lerp(D.xy,turn(.33,D.xy),isRing);
 float3 c3=lerp(lerp(thcy,thbl,ss(-.1,.45,-D.y*.8+D.x*.4)),thvi,ss(.15,.75,-D.y+D.x*.5));c3=lerp(c3,thcy*.8,isRing)*tint;
 float bD=.72*(.55+.6*ss(-.8,.8,D.z));
 if(t<snap){
  float w2=(MODE==1||MODE==7)?0.0:ease((MODE==5?2.3:t1)+dl*.8,(MODE==5?2.3:t1)+.62+dl*.8,t);
  p=lerp(B,D,w2)*(MODE==1?1.0:MODE==7?1.0-.30*ss(snap-.22,snap,t):1.0-.42*ss(snap-.30,snap,t));
  c=lerp(c1,c3,w2);b=lerp(b1,bD,w2)*ss(0.0,.55,t+r.w*.3)*(1.0+.8*ss(snap-.3,snap,t));return;
 }
 float x=t-snap,loose=step(.70,r2.z);float3 E,c4;float b4;
 if(MODE==1){
  // the crown: threads thrown straight out of the edge, longest above and below
  float an=r.x*TAU,m=n3(float3(cos(an)*4.0,sin(an)*4.0,3.0)),m2=n3(float3(cos(an)*17.0,sin(an)*17.0,7.0));
  float len=(.16+1.5*pow(m,2.0)*(.5+m2))*(1.0-exp(-x*5.0))*(1.0+.05*sin(t*2.0+an*3.0));float u=pow(r.y,1.7);
  float gr=.515+len*u+loose*(1.0-exp(-x*3.0))*x*(1.0+2.0*r2.y);gr*=1.0-tail*(.035+.05*u);
  E=float3(cos(an+x*.05)*gr,sin(an+x*.05)*gr,(r2.x-.5)*.1);
  c4=lerp(lerp(float3(.85,.98,1.0),thcy,ss(.0,.30,gr-.52)),lerp(thbl,thvi,ss(.6,1.1,gr-.5)),ss(.22,.7,gr-.52));
  b4=lerp(.62*(1.1-u),.9*exp(-x*1.6),loose);
 }else{
  // the logo, in crystal depth
  E=lerp(float3(L.xy,(r2.x-.5)*.16),(MODE==7?B:D)*.35,exp(-x*(6.5+4.0*r2.y)));
  E=lerp(E,normalize(D+1e-3)*(.4+min(x,1.4)*(1.6+2.4*r2.y)*(1.0+WIDE*(.4+abs(normalize(D+1e-3).x)*1.2))),loose);
  float th=.42*sin(x*1.05)*exp(-x*.55)+.06;E.xz=turn(th,E.xz);
  c4=lerp(lerp(float3(.8,1.0,1.0),thcy,ss(0.0,.4,L.z)),lerp(thbl,thvi,ss(.6,1.0,L.z)),ss(.35,.75,L.z));c4=lerp(c4,float3(1.0,.97,.9)*1.2,step(.5,L.w));
  c4=lerp(c4,lerp(thcy,thgo,step(.6,r2.y)),loose);b4=lerp(.42,.9*exp(-x*1.5),loose*(1.0+.6*WIDE));
 }
 // the way back: unravel into the spiral, then weave the circle again
 float k1=ease(bk+dl,bk+.55+dl,t),k2=ease(bk+.92+dl*.8,bk+1.42+dl*.8,t);
 float eA=atan2(E.y,E.x),eR=length(E.xy),sr=sp.y*.82*(1.0+1.5*WIDE*r.y);
 float ga=lerp(eA,beside(eA-1.6,sp.x),k1),gr=lerp(eR,sr,k1);float3 S=float3(cos(ga)*gr,sin(ga)*gr,lerp(E.z,(r2.y-.5)*.1,k1));S.yz=turn(.62*k1,S.yz);
 float back=.85;if(MODE==7){float3 c5;float b5;deep(t,lerp(.9,-.15,ease(bk,bk+.8,t)),r,r2,S,c5,b5);if(r2.z<.90)S=S*.80+float3(0.0,.25+.35*ease(bk+.4,bk+1.2,t),0.0);else back=b5;S=lerp(E,S,k1);cs=c5;}
 p=lerp(S,D,k2);c=lerp(lerp(c4,cs,k1),c3,k2);b=lerp(lerp(b4,back,k1),bD*1.05,k2);
}
struct Thread{float4 at:SV_Position;float3 color:COLOR0;};
Thread thread(float4 L:LOGO,uint n:SV_VertexID){Thread o;
 float id=float(n>>1);float4 r=float4(h11(id*1.37+.7),h11(id*2.11+5.3),h11(id*3.73+9.1),h11(id*.917+2.2));float4 r2=float4(h11(id*1.93+31.0),h11(id*2.57+17.0),h11(id*4.13+3.0),h11(id*1.19+43.0));
 float tail=float(n&1);float dt=.030*(1.0-.5*step(snap,T));
 float t=T-tail*dt;if(T>=snap)t=max(t,snap);
 bool strand=MODE==7&&(T<snap||(T>bk+.2&&T<bk+1.0));
 if(strand&&r2.z<.90){t=T;r.y=min(r.y*.985+tail*.028,1.0);}
 if((MODE==3||MODE==5)&&T<snap){t=T;r.x+=tail*(MODE==3?.0052:.0085)*(1.0-ss(2.3,2.6,T)*float(MODE==5)*.6);}
 float3 p,c;float b;place(L,t,tail,r,r2,p,c,b);
 if(MODE==2&&T<snap){float k=.42*(.8+.4*r2.x);if(floor(r.z+T*k)!=floor(r.z+(T-dt)*k))b=0.0;}
 float cam=3.0-.25*ease(1.0,snap,T)+.28*hit(snap,5.0);
 float zz=cam-p.z;float2 q=p.xy*2.6/max(zz,.05);if(MODE==1)q*=lerp(1.0,cam/2.6,1.0-ss(bk,bk+.5,T));
 q+=.014*hit(snap,7.0)*float2(sin(T*91.0),cos(T*77.0));
 float k=KK;float2 pixel=(q-P0)/Pk;
 o.at=float4(pixel/R*float2(2,-2)+float2(-1,1),zz<.06?2.0:0.0,1.0);
 float tw=.6+.4*sin(id*7.0+T*5.0);
 o.color=c*b*tw*(1.0-tail*(((MODE==3||MODE==5)&&T<snap)||strand?.2:.85))*clamp(2.6/zz,.1,2.2)*ss(.05,.7,zz)*DENS*k/1000.0;
 return o;
}
float4 light(Thread i):SV_Target{return float4(i.color,1);}

// --- Behind the threads: clouds, the logo in crystal, rays and rings
float4 crystal(Full i0):SV_Target{float4 at=i0.at;float2 p=(P0+at.xy*Pk);float on=step(snap,T),post=after(snap);
 float r=length(p),a=atan2(p.y,p.x);float2 d=float2(cos(a),sin(a));
 float3 cy=float3(.10,.86,1.0),vi=float3(.52,.24,1.0),bl=float3(.08,.28,1.0);
 float gather=ss(.9,snap-.1,T);
 float gone=ss(bk,bk+.42,T);float3 c=stars(p*.7,.12)*.4*ss(.1,.8,T);
 // clouds of light behind, thicker in the middle
 float n=fbm3(float3(p*1.3+.2*T*float2(.3,.1),T*.12));float m=fbm3(float3(p*2.6-T*.05,4.0));
 c+=lerp(bl,vi,n)*pow(n*m*1.9,2.2)*exp(-r*1.15*(1.0-.55*WIDE))*(.10+.32*gather)*(1.0+.6*on);
 c+=cy*exp(-r*r*lerp(60.0,5.0,gather))*.10*(1.0-on)*ss(.2,.8,T)*(MODE==0||MODE==3?1.0:ss(1.7,2.5,T));
 if(MODE==7){ // deep water, with light from above
  float dpt=ss(-1.6,1.5,p.y);c=c*.35+lerp(float3(.001,.006,.022),float3(.006,.050,.115),dpt*dpt)*ss(0.0,.6,T)*(1.0-.35*on);
  float w=p.x/(2.7-p.y);float beam=pow(n3(float3(w*13.0,T*.35,1.0)),2.6)*.8+pow(n3(float3(w*29.0+T*.2,T*.5,7.0)),3.0)*.5;c+=beam*float3(.05,.42,.62)*pow(dpt,1.6)*.55*ss(.1,1.0,T);
  float ca=1.0-abs(2.0*n3(float3(p.x*3.0/(2.4-p.y),T*.7,p.y*.8))-1.0);c+=pow(ca,10.0)*float3(.03,.20,.28)*pow(dpt,3.0)*.7;}
 float squeeze=ss(snap-.32,snap,T)*(1.0-on);c+=float3(.7,.95,1.0)*exp(-r*r*26.0)*squeeze*.6;
 if(on>.5){
  float th=.42*sin(post*1.05)*exp(-post*.55)+.06;float2 q=p;q.x/=cos(th);q.x*=1.0+q.x*sin(th)*.33;q/=1.07+.05*exp(-post*5.0);
  float melt=ss(gone*1.25-.25,gone*1.25,n3(float3(q*9.0,3.0))*.7+.3*frac(n*7.0))*step(gone,.999);
  float2 uv=q/1.5*float2(1.0,1.0)+.5;float4 L=(uv.x>0.0&&uv.x<1.0&&uv.y>0.0&&uv.y<1.0)?logo.SampleLevel(linearClamp,float2(uv.x,1.0-uv.y),logoLod):((float4)(0));
  // a solid piece of crystal: its sides, drawn from back to front
  float3 side=((float3)(0));float sa=0.0;for(int i=9;i>0;i--){float2 o=float2(sin(th)*.42,-.10)*(float(i)*.034);float2 k=q+o;float2 v=k/1.5+.5;float4 M=logo.SampleLevel(linearClamp,float2(v.x,1.0-v.y),logoLod)*step(abs(k.x),.74)*step(abs(k.y),.74);side=lerp(side,M.rgb*M.rgb*float3(.10,.17,.34)*(1.25-.09*float(i)),M.a);sa=max(sa,M.a);}
  c=lerp(c,side,sa*melt*(1.0-exp(-post*9.0)));
  float gem=n3(float3(q*float2(5.0,3.0)+float2(q.y*4.0,0.0),th*9.0));L.rgb*=.72+.62*pow(gem,1.4)+.35*exp(-pow((L.a-.5)*3.0,2.0));
  float in1=(1.0-exp(-post*9.0))*melt;float sweep=exp(-pow((q.x*.8+q.y*.5+1.1-post*1.75)*5.0,2.0));
  c=lerp(c,L.rgb*L.rgb*(.95+1.7*sweep+1.5*exp(-post*6.0)),L.a*in1);
  float ray=pow(n3(float3(d*7.0,post*.5)),3.0)*exp(-r*1.5)*(.25+1.4*exp(-post*3.0));c+=ray*lerp(cy,vi,ss(.2,1.0,r))*.8*(1.0-gone);c+=lerp(cy,vi,.3)*exp(-r*r*4.0)*.16*gone*(1.0-ss(bk+.9,bk+1.35,T));
  for(int j=0;j<2;j++){float g=r-(.2+post*(3.8-1.4*float(j)));c+=exp(-post*(4.2+float(j))*(1.0-.55*WIDE))*(exp(-g*g*6000.0)*2.4+exp(-abs(g)*18.0)*step(g,0.0)*.4)*lerp(cy,float3(1.0,.5,.15),float(j)*.8);}
  c+=exp(-post*5.5)*(exp(-abs(p.y)*150.0)*exp(-abs(p.x)*.8*(1.0-.5*WIDE))*float3(.75,.95,1.0)*6.0);
  c+=exp(-post*13.0)*float3(.4,.8,1.0)*exp(-r*2.0)*.8;
 }
 return float4(max(c,0.0)*(1.0-air),1);}

// --- The name
float4 title(Full i0):SV_Target{float4 at=i0.at;float2 p=(P0+at.xy*Pk);
 float x=max(0.0,T-wt);float grow=1.045-.045*exp(-x*2.0);float2 q=(p-float2(0.0,-.865))/grow;
 float2 uv=q/float2(1.24,.155)+.5;float a=0.0;if(uv.x>0.0&&uv.x<1.0&&uv.y>0.0&&uv.y<1.0)a=1.0;
 float4 w=name.SampleLevel(linearClamp,float2(uv.x,1.0-uv.y),wordLod)*a;
 float f=x*1.9-.05;float rev=ss(f,f-.22,uv.x);float hot=exp(-pow((uv.x-f+.12)*9.0,2.0));
 return float4(w.rgb*w.rgb*rev*(.95+4.0*hot)*step(wt,T)*(1.0-ss(bk+.02,bk+.32,T-uv.x*.12)),1);}

// --- Glow, smaller and smaller
float3 soften(float2 u){float3 c=source.SampleLevel(linearClamp,u,0).rgb;return lerp(c,min(c,((float3)(30.0)))*smoothstep(.0,1.1,max(c.r,max(c.g,c.b))+.12),first);}
float4 down(Full i0):SV_Target{float2 u=i0.at.xy*px;float2 h=px*.5;return float4((soften(u)*4.0+soften(u+h*float2(1,1))+soften(u+h*float2(-1,1))+soften(u+h*float2(1,-1))+soften(u-h)+.0)/8.0,1);}

// --- and back up
float4 up(Full i0):SV_Target{float2 u=i0.at.xy*px;float3 c=source.SampleLevel(linearClamp,u,0).rgb*4.0;
 c+=(source.SampleLevel(linearClamp,u+float2(sp.x,0),0).rgb+source.SampleLevel(linearClamp,u-float2(sp.x,0),0).rgb+source.SampleLevel(linearClamp,u+float2(0,sp.y),0).rgb+source.SampleLevel(linearClamp,u-float2(0,sp.y),0).rgb)*2.0;
 c+=source.SampleLevel(linearClamp,u+sp,0).rgb+source.SampleLevel(linearClamp,u-sp,0).rgb+source.SampleLevel(linearClamp,u+float2(sp.x,-sp.y),0).rgb+source.SampleLevel(linearClamp,u+float2(-sp.x,sp.y),0).rgb;return float4(c/16.0*.72,1);}

// --- The spark: all that is left of the picture, and it jumps to where GODVIEW lives
float zig(float y,float s){return (n3(float3(y*2.1,s,1.0))-.5)*.62+(n3(float3(y*6.3,s,5.0))-.5)*.20+(n3(float3(y*19.0,s,9.0))-.5)*.065;}
float ln(float d){d=abs(d);return .0045/(d+.0022)+exp(-d*16.0)*.16;}
float3 spark(float2 p,float k){ // k: seconds since the picture began to shrink
 float3 c=0,end=float3(.12,.82,1.0)*tint,other=float3(.55,.28,1.0)*tint;
 float2 to=orb.xy*ease(.52,.66,k);float sr=length(p-to);
 c+=ss(.25,.47,k)*(1.0-ss(.66,.78,k))*(exp(-sr*sr*900.0)*3.0+.010/(sr+.02))*lerp(end,((float3)(1.0)),.5);
 float jd=k-.52;[branch]if(jd>0.0){ // the way there, u from 0 to 1, and how far beside it
  float far=max(length(orb.xy),.05);float2 way=orb.xy/far;float u=dot(p,way),v=p.x*way.y-p.y*way.x,at=saturate(u/far);
  float x=zig(u*1.5,floor(T*30.0))*.5*sin(at*3.1416);
  float d=length(float2(v-x,max(-u,0.0)+max(u-far,0.0)));c+=float3(.7,.93,1.0)*ln(d)*exp(-d*5.0)*1.8*exp(-max(jd-.05,0.0)*9.0)*ss(.10,-.02,u-lerp(0.0,far+.05,saturate(jd/.06)));}
 float od=k-.64;[branch]if(od>0.0){float r=length(p-orb.xy)/orb.z;float an=atan2(p.y-orb.y,p.x-orb.x);float wv=.10*(n3(float3(cos(an)*3.0,sin(an)*3.0,T*9.0))-.5)*exp(-od*2.0);
  c+=lerp(end,other,ss(.3,-.6,sin(an)))*(.05/(abs(r-.94+wv)+.035))*exp(-od*2.2)*1.3+exp(-r*r*1.2)*float3(.4,.85,1.0)*tint*exp(-od*7.0)*.30;float rg=r-1.0-od*7.0;c+=exp(-rg*rg*30.0)*end*exp(-od*6.0)*1.4;}
 return c;}

// --- The finished picture, also while it flies to the small bar
float3 aces(float3 x){return clamp((x*(2.51*x+.03))/(x*(2.43*x+.59)+.14),0.0,1.0);}
float3 tone(float3 col){float pk=max(col.r,max(col.g,col.b))+1e-5;float3 hue=col/pk;float v=aces(((float3)(pk*.95))).r;float3 a=aces(col*.95);return pow(lerp(a,lerp(hue,((float3)(1.0)),pow(v,7.0)*.75)*v,.62),((float3)(1.0/2.2)));}
float4 finish(Full i0):SV_Target{
 float4 at=i0.at;float2 s=(P0+at.xy*Pk);
 float2 c=(s-land.xy)/land.z;                    // back into picture space while it flies to the bar
 float2 uv=(c-P0)/Pk/R;float lod=max(0.0,log2(share/land.z));
 float hitn=hit(snap,6.0);float2 ca=c/Pk/R*2*(.0011+.0085*hitn);
 float3 col=float3(source.SampleLevel(linearClamp,uv+ca,lod).r,source.SampleLevel(linearClamp,uv,lod).g,source.SampleLevel(linearClamp,uv-ca,lod).b);
 float3 b=glow.SampleLevel(linearClamp,uv,0).rgb;
 float j=h21(at.xy+T*60.0);float3 ry=((float3)(0));float2 st=(uv-clamp(-P0/Pk/R,-1,2))*.0728;float2 v=uv-st*j;float w=1.4;for(int i=0;i<10;i++){ry+=glow.SampleLevel(linearClamp,v,0).rgb*w;v-=st;w*=.863;}
 col+=b*.085+ry*.0036*rays;
 float ed=smoothstep(1.0,.30,length(uv*2.0-1.0));col*=lerp(1.0,ed,smoothstep(1.0,.90,land.z)*(1.0-air));
 col*=1.0-.30*smoothstep(.7,1.9,length(c));
 col=tone(col);
 col+=(h21(at.xy+frac(T)*431.0)-.5)*.022*(1.0-air);
 float rad=length(s-land.xy),m=land.w;float in1=smoothstep(m+.006,m-.006,rad);
 float al=in1*fade.x*fade.y;float br=max(col.r,max(col.g,col.b));al*=lerp(1.0,clamp((br-.035)*2.2,0.0,1.0),air);col*=1.0+.55*air;
 float q=(rad-m);float gl=(exp(-abs(q)*60.0)*.9+exp(-max(0.0,q)*9.0)*.28*step(0.0,q))*step(m,2.6)*fade.y*(1.0-step(.0001,air));
 float3 g=float3(.45,.93,1.0)*pow(tint,1.0/2.2)*gl;
 float3 o=clamp(col-.03*air,0.0,1.0)*lerp(al,in1*fade.x*fade.y,air)+g*(1.0-al*.5);o=min(o,1.0);
 // Light over the desktop on the way back may add to it. Everywhere else it covers what is behind it.
 float cov=saturate(max(al,air>0.0?g.b:max(o.r,max(o.g,o.b))));
 [branch]if(T>jump){
  float k=T-jump,here=step(k,.4999);o*=here;cov*=here; // Of the picture only a point is left, and the spark takes over.
  float3 light=tone(spark(s,k))*fade.y;float lb=max(light.r,max(light.g,light.b));light*=smoothstep(.02,.14,lb);
  o=min(o+light,1.0);cov=saturate(cov+max(light.r,max(light.g,light.b)));
 }
 return float4(o,cov);
}
