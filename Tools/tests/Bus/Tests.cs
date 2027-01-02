// dotnet run --project Tools/tests/Bus
using System;
using Redes.Core;

namespace UnityEngine { public static class Debug { public static int Errors; public static void LogException(Exception e) => Errors++; } }

public static class Tests
{
    private readonly struct Ping { public readonly int N; public Ping(int n) => N = n; }

    public static int Main()
    {
        int failed = 0, total = 0;
        void Check(string name, bool ok) { total++; if (!ok) failed++; Console.WriteLine((ok ? "OK    " : "FALLA ") + name); }

        int a = 0, b = 0;
        Action<Ping> first = p => a += p.N, second = p => b += p.N, broken = _ => throw new Exception("x");
        GameBus.Emit(new Ping(1));
        Check("sin oyentes no pasa nada", a == 0);
        GameBus.On(first); GameBus.On(broken); GameBus.On(second);
        GameBus.Emit(new Ping(2));
        Check("llega a todos aunque uno falle", a == 2 && b == 2 && UnityEngine.Debug.Errors == 1);
        GameBus.Off(broken); GameBus.Off(first);
        GameBus.Emit(new Ping(3));
        Check("quien se va deja de recibir", a == 2 && b == 5);

        int late = 0;
        Action<Ping> joins = null;
        joins = _ => { GameBus.Off(joins); GameBus.On<Ping>(p => late += p.N); };
        GameBus.On(joins);
        GameBus.Emit(new Ping(4));
        Check("suscribirse durante un aviso entra en el siguiente", late == 0 && b == 9);
        GameBus.Emit(new Ping(1));
        Check("y desde ahi recibe", late == 1);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) GameBus.Emit(new Ping(1));
        Check("publicar no genera basura", GC.GetAllocatedBytesForCurrentThread() - before == 0);

        Console.WriteLine($"{total - failed}/{total}");
        return failed;
    }
}
