using System.Collections.Generic;
using System.Diagnostics;

namespace Flutwerk
{
    // Zeitmessung einzelner Abschnitte in der Vorschau. Im fertigen Spiel lässt der Compiler alle Aufrufe weg.
    public static class Cost
    {
        static readonly Stopwatch clock=Stopwatch.StartNew();
        static double last;
        public static readonly Dictionary<string,double> Parts=new Dictionary<string,double>();
        [Conditional("FLUTWERK_PREVIEW")] public static void Start()=>last=clock.Elapsed.TotalMilliseconds;
        [Conditional("FLUTWERK_PREVIEW")] public static void Mark(string part){
            double now=clock.Elapsed.TotalMilliseconds;Parts.TryGetValue(part,out var sum);Parts[part]=sum+now-last;last=now;
        }
    }
}
