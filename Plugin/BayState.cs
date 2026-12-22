using System.Globalization;
namespace HaxBayDoors;
internal sealed record BayState(float Fraction,int Direction)
{
    const string Marker="|HaxBayDoors1=";
    internal string Encode()=>Marker+(Direction+1).ToString(CultureInfo.InvariantCulture)+Fraction.ToString("R",CultureInfo.InvariantCulture);
    internal static string Strip(string name){
        int i=name.LastIndexOf(Marker,StringComparison.Ordinal);
        return i<0?name:name[..i];
    }
    internal static BayState? Read(string? name){
        if(name==null)return null;
        int i=name.LastIndexOf(Marker,StringComparison.Ordinal);
        if(i<0)return null;
        var tail=name.AsSpan(i+Marker.Length);
        if(tail.Length is <2 or >24||tail[0] is <'0' or >'2'||
            !float.TryParse(tail[1..],NumberStyles.Float,CultureInfo.InvariantCulture,out float f)||!float.IsFinite(f)||f<0||f>1)return null;
        return new(f,tail[0]-'1');
    }
}
