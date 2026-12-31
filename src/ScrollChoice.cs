using System;
using System.Drawing;

namespace DrewOrbit;

// Compare actual ancestor relationships, never rectangle size. Track the
// deepest node even when returning the center, to detect competing siblings.
internal sealed class ScrollChoice<T>(T? centerOwner,Point center,Func<T,T,bool> ancestor) where T:class
{
    (T Owner,Point Point)? deepest=centerOwner==null?null:(centerOwner,center);
    internal bool Ambiguous {get;private set;}
    internal (T Owner,Point Point)? Target=>Ambiguous?null:
        centerOwner!=null?(centerOwner,center):deepest;

    internal void Consider(T owner,Point point){
        if(Ambiguous)return;
        if(deepest is {} prior){
            if(ancestor(owner,prior.Owner))return;
            if(!ancestor(prior.Owner,owner)){
                Ambiguous=true;
                return;
            }
        }
        deepest=(owner,point);
    }
}
