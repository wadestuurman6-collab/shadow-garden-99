using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Versioning;

// Inspect the compiled calls, not just the source: Mono has String.Trim(char),
// but MusicBee's .NET Framework runtime only supports the char[] overload.
internal static class CompatibilityChecks
{
    private static int checks;
    private static void Verify(bool value, string label)
    { checks++; if (!value) throw new Exception("FAILED: " + label); Console.WriteLine("PASS " + label); }

    private static int Main(string[] args)
    {
        try
        {
            Assembly dll = Assembly.LoadFrom(args.Length > 0 ? args[0] : "mb_ShadowGardenKaraoke.dll");
            var opcodes = new Dictionary<short,OpCode>();
            foreach (FieldInfo field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
                if (field.FieldType == typeof(OpCode)) { OpCode op=(OpCode)field.GetValue(null); opcodes[op.Value]=op; }
            int trimArray=0, trimChar=0, inspected=0;
            foreach (Type type in dll.GetTypes())
            {
                var methods = new List<MethodBase>(type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));
                methods.AddRange(type.GetConstructors(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic));
                foreach (MethodBase method in methods)
                {
                    MethodBody body=method.GetMethodBody(); if(body==null)continue;
                    byte[] il=body.GetILAsByteArray(); inspected++;
                    for(int offset=0;offset<il.Length;)
                    {
                        byte first=il[offset++];short code=first==0xfe?(short)(0xfe00|il[offset++]):(short)first;
                        OpCode op=opcodes[code];int size;
                        if(op.OperandType==OperandType.InlineMethod)
                        {
                            int token=BitConverter.ToInt32(il,offset);
                            MethodBase call=method.Module.ResolveMethod(token,type.GetGenericArguments(),method.IsGenericMethod?method.GetGenericArguments():Type.EmptyTypes);
                            if(call.DeclaringType==typeof(string) && call.Name=="Trim")
                            {
                                ParameterInfo[] parameters=call.GetParameters();
                                if(parameters.Length==1 && parameters[0].ParameterType==typeof(char))
                                { trimChar++; Console.WriteLine("INCOMPATIBLE CALL: "+type.FullName+"."+method.Name+" -> String.Trim(char)"); }
                                if(parameters.Length==1 && parameters[0].ParameterType==typeof(char[]))trimArray++;
                            }
                        }
                        switch(op.OperandType)
                        {
                            case OperandType.InlineNone:size=0;break;
                            case OperandType.ShortInlineBrTarget:case OperandType.ShortInlineI:case OperandType.ShortInlineVar:size=1;break;
                            case OperandType.InlineVar:size=2;break;
                            case OperandType.InlineI8:case OperandType.InlineR:size=8;break;
                            case OperandType.InlineSwitch:size=4+4*BitConverter.ToInt32(il,offset);break;
                            default:size=4;break;
                        }
                        offset+=size;
                    }
                }
            }
            Verify(trimChar==0,"Compiled DLL has no String.Trim(char) calls");
            Verify(trimArray>=2,"Both artwork paths call String.Trim(char[])");
            Verify(inspected>100,"All plugin method bodies were inspected ("+inspected+")");
            var framework=(TargetFrameworkAttribute)Attribute.GetCustomAttribute(dll,typeof(TargetFrameworkAttribute));
            Verify(framework!=null && framework.FrameworkName==".NETFramework,Version=v4.8","DLL declares the .NET Framework 4.8 target");
            Verify(dll.GetName().Version==new Version(35,0,0,0),"DLL version identifies 999 Forever Edition V35.0.0");
            PortableExecutableKinds kinds;ImageFileMachine machine;dll.ManifestModule.GetPEKind(out kinds,out machine);
            Verify(machine==ImageFileMachine.I386 && (kinds&PortableExecutableKinds.Required32Bit)!=0,"DLL targets MusicBee's x86 process");
            foreach(AssemblyName reference in dll.GetReferencedAssemblies())
                if(reference.Name=="mscorlib")Verify(reference.Version==new Version(4,0,0,0),"CLR core-library reference uses Framework 4");
            Console.WriteLine("ALL COMPATIBILITY CHECKS PASSED ("+checks+")");return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}

