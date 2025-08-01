type Sample = {
    name: string;
    programText: string;
}

export const samples: Sample[] = [
    {
        name: "Hello World",
        programText: `
using System;
using CilJs.Runtime.TranslatorServices;

public class Program
{
    [JsReplace("alert({0})")]
    public static extern void Alert(string s);

    public static void Main()
    {
        Alert("Hello World");
        Console.WriteLine("Hello Console");
    }
}
`
    },

    {
        name: "Reflection",
        programText: `
using System;
using System.Reflection;

class A { }

class B : A, I2 { }

class X<T>: I3<T> { }

interface I { }
interface I2 : I { }
interface I3<T>: I { }

class Program
{
    public static void Main()
    {
        System.Console.WriteLine(typeof(A).Name);
        System.Console.WriteLine(typeof(int).Name);
        System.Console.WriteLine(typeof(string).Name);
        System.Console.WriteLine(typeof(bool).Name);

        System.Console.WriteLine(typeof(A).FullName);
        System.Console.WriteLine(typeof(int).FullName);
        System.Console.WriteLine(typeof(string).FullName);
        System.Console.WriteLine(typeof(bool).FullName);

        System.Console.WriteLine(typeof(A).FullName);
        System.Console.WriteLine(new A().GetType().FullName);
        System.Console.WriteLine(new A().GetType().Equals(typeof(A)));
        System.Console.WriteLine(new A().GetType().Equals(typeof(string)));
        System.Console.WriteLine("".GetType().Equals(typeof(string)));
        System.Console.WriteLine("".GetType().Equals(typeof(A)));
        System.Console.WriteLine(1.GetType().Equals(typeof(A)));
        System.Console.WriteLine(1.GetType().Equals(typeof(int)));
        System.Console.WriteLine(1.GetType().FullName);

        System.Console.WriteLine(typeof(A).AssemblyQualifiedName.Replace(".clr", ".ciljs"));
        System.Console.WriteLine(typeof(X<A>).FullName.Replace(".clr", ".ciljs"));
        System.Console.WriteLine(new X<A>().GetType().FullName.Replace(".clr", ".ciljs"));
        System.Console.WriteLine(new X<A>().GetType().Equals(typeof(X<>)));
        System.Console.WriteLine(new X<A>().GetType().Equals(typeof(X<B>)));
        System.Console.WriteLine("".GetType().Equals(typeof(X<>)));

        System.Console.WriteLine(typeof(X<>).MakeGenericType(new[] { typeof(A) }).Equals(typeof(X<A>)));

        System.Console.WriteLine(typeof(object).GetTypeInfo().BaseType == null);
        System.Console.WriteLine(typeof(A).GetTypeInfo().BaseType.Equals(typeof(object)));
        System.Console.WriteLine(typeof(A).GetTypeInfo().BaseType.Equals(typeof(B)));
        System.Console.WriteLine(typeof(B).GetTypeInfo().BaseType.Equals(typeof(A)));
    }
}`
    },
    {
        name: "Wasm",
        programText: `
using System;
using CilJs.Runtime.TranslatorServices;

public class Program
{
    [Wasm]
    public static int Add(int a, int b) { return a + b; }
    
    [Wasm]
    public static int Factorial(int n)
    {
        if (n <= 1) return 1;
        return n * Factorial(n - 1);
    }

    public static void Main()
    {
        Console.WriteLine(Add(321, 123));
        Console.WriteLine(Factorial(10));
    }
}`
    }
];
