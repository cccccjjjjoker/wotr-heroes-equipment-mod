// Offline reader. dnlib parses metadata and IL without loading the game into the CLR.
using System;
using System.Linq;
using System.Text;
using dnlib.DotNet;

class WotrMetadata
{
    static void Emit(params object[] columns)
    {
        Console.WriteLine(string.Join("\t", columns.Select(x => (x ?? "").ToString()
            .Replace("\t", " ").Replace("\r", " ").Replace("\n", " ").Replace("\0", ""))));
    }

    static string Access(MethodDef m)
    {
        if (m.IsPublic) return "public";
        if (m.IsPrivate) return "private";
        if (m.IsFamily) return "protected";
        return m.Access.ToString();
    }

    static string TypeText(TypeSig sig)
    {
        return sig.FullName.Contains("<") ? sig.FullName : sig.TypeName;
    }

    static string Signature(MethodDef m)
    {
        return Access(m) + (m.IsStatic ? " static " : " ") + TypeText(m.ReturnType) + " " + m.Name + "(" +
            string.Join(", ", m.Parameters.Where(p => !p.IsHiddenThisParameter)
                .Select(p => TypeText(p.Type) + " " + p.Name)) + ")";
    }

    static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        using (var module = ModuleDefMD.Load(args[0]))
        {
            bool found = false;
            foreach (var t in module.GetTypes())
            {
                if (args.Length > 1)
                {
                    if (t.Name.String != args[1] && t.FullName != args[1]) continue;
                    foreach (var m in t.Methods.Where(m => m.Name.String == args[2] && m.HasBody))
                    {
                        found = true;
                        Emit(t.FullName + " " + Signature(m));
                        foreach (var instruction in m.Body.Instructions) Emit(instruction);
                    }
                    continue;
                }
                var attr = t.CustomAttributes.FirstOrDefault(c => c.TypeFullName.EndsWith(".TypeIdAttribute"));
                string id = attr == null || attr.ConstructorArguments.Count == 0 ? "" :
                    attr.ConstructorArguments[0].Value.ToString();
                Emit("T", t.MDToken.Raw, t.Name, t.FullName, t.BaseType, id);
                foreach (var f in t.Fields)
                    Emit("M", t.MDToken.Raw, f.Name, "field", f.Access + " " + TypeText(f.FieldType) + " " + f.Name +
                        (f.HasConstant ? " = " + f.Constant.Value : ""));
                foreach (var p in t.Properties)
                    Emit("M", t.MDToken.Raw, p.Name, "prop", TypeText(p.PropertySig.RetType) + " " + p.Name + " {" +
                        (p.GetMethod == null ? "" : " " + Access(p.GetMethod) + " get") +
                        (p.SetMethod == null ? "" : " " + Access(p.SetMethod) + " set") + " }");
                foreach (var m in t.Methods.Where(m => !m.IsGetter && !m.IsSetter))
                    Emit("M", t.MDToken.Raw, m.Name, "method", Signature(m));
            }
            return args.Length > 1 && !found ? 1 : 0;
        }
    }
}
