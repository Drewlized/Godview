using System;
using System.Dynamic;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace DrewOrbit;

/// <summary>
/// One object inside LibreOffice. C# asks every program for a list of its commands before the first call. LibreOffice has
/// none to give, and the call fails. This asks for each command by its name instead, as scripts do.
/// </summary>
sealed class LibreLink(object real):DynamicObject
{
    internal static object? Wrap(object? got)=>got switch{
        null or string or LibreLink=>got,
        object[] list=>list.Select(Wrap).ToArray(),
        _=>Marshal.IsComObject(got)?new LibreLink(got):got};
    static object? Bare(object? given)=>given switch{LibreLink link=>link.Real,object[] list=>list.Select(Bare).ToArray(),_=>given};
    object Real=>real;
    public override bool TryInvokeMember(InvokeMemberBinder binder,object?[]? args,out object? result){result=Ask(binder.Name,BindingFlags.InvokeMethod,args??[]);return true;}
    public override bool TryGetMember(GetMemberBinder binder,out object? result){result=Ask(binder.Name,BindingFlags.GetProperty);return true;}
    public override bool TrySetMember(SetMemberBinder binder,object? value){Ask(binder.Name,BindingFlags.SetProperty,value);return true;}
    object? Ask(string name,BindingFlags how,params object?[] args)
    {
        try{return Wrap(real.GetType().InvokeMember(name,how,null,real,args.Select(Bare).ToArray(),System.Globalization.CultureInfo.InvariantCulture));}
        // The reason inside LibreOffice. The callers know what to do with a COMException.
        catch(TargetInvocationException e)when(e.InnerException is COMException inner){ExceptionDispatchInfo.Throw(inner);throw;}
        catch(Exception e)when(e is TargetInvocationException or MissingMemberException or ArgumentException or InvalidCastException or NotImplementedException){
            throw new COMException(name+": "+(e.InnerException??e).Message,(e.InnerException??e).HResult);
        }
    }
}
