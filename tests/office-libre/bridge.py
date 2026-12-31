# Lets the C# test talk to a real LibreOffice on Linux, where there is no Automation bridge.
# One JSON request per line on stdin, one JSON answer per line on stdout. Only for this test.
import json, sys, time, uno
from com.sun.star.uno import Exception as UnoException, RuntimeException

port = sys.argv[1]
resolver = uno.getComponentContext().ServiceManager.createInstance("com.sun.star.bridge.UnoUrlResolver")
for wait in range(60):
    try:
        context = resolver.resolve(f"uno:socket,host=127.0.0.1,port={port};urp;StarOffice.ComponentContext")
        break
    except UnoException:
        time.sleep(0.5)
manager = context.ServiceManager
objects = {0: manager}


def out(value):
    """What the Automation bridge would give: plain values, lists, or an object."""
    if value is None or isinstance(value, (bool, int, float, str)):
        return value
    if isinstance(value, uno.Enum):
        t = uno.getTypeByName(value.typeName)
        names = enum(value.typeName)
        return names.index(value.value)
    if isinstance(value, uno.ByteSequence):
        return {"list": list(value.value)}
    if isinstance(value, (tuple, list)):
        return {"list": [out(v) for v in value]}
    objects[len(objects)] = value
    return {"object": len(objects) - 1}


def enum(name, known={}):
    if name not in known:
        types = context.getValueByName("/singletons/com.sun.star.reflection.theTypeDescriptionManager")
        known[name] = list(types.getByHierarchicalName(name).getEnumNames())
    return known[name]


class Typed:
    """A list with the type of its items, for the places where LibreOffice does not work it out."""
    def Set(self, kind, items):
        self.kind, self.items = kind, items


def into(value):
    if isinstance(value, dict) and "object" in value and isinstance(objects[value["object"]], Typed):
        typed = objects[value["object"]]
        return uno.Any(typed.kind, typed.items)
    if isinstance(value, dict):
        if "object" in value:
            return objects[value["object"]]
        if "list" in value:
            return tuple(into(v) for v in value["list"])
        kind, v = value["kind"], value["value"]
        return uno.Any(kind, v)
    return value


def plain(value):
    return value.value if isinstance(value, uno.Any) else value


for line in sys.stdin:
    ask = json.loads(line)
    try:
        of, name = objects[ask["of"]], ask["name"]
        if ask["do"] == "call":
            args = [into(a) for a in ask["args"]]
            if name == "Bridge_GetStruct":
                answer = uno.createUnoStruct(args[0])
            elif name == "Bridge_GetValueObject":
                answer = Typed()
            elif of is manager and name == "createInstance":
                answer = manager.createInstanceWithContext(args[0], context)
            elif name == "setPropertyValue":
                uno.invoke(of, name, tuple(args))
                answer = None
            else:
                args = [plain(a) for a in args]
                if name == "setDataArray":
                    args = [tuple(tuple(plain(v) for v in row) for row in args[0])]
                answer = uno.invoke(of, name, tuple(args)) if name == "sort" else getattr(of, name)(*args)
        elif ask["do"] == "set":
            setattr(of, name, into(ask["args"][0]))
            answer = None
        else:
            answer = getattr(of, name)
        print(json.dumps({"ok": out(answer)}), flush=True)
    except Exception as e:  # noqa: BLE001, the test wants every one of them
        print(json.dumps({"error": f"{type(e).__name__} {ask['name']}: {e}"[:400]}), flush=True)
