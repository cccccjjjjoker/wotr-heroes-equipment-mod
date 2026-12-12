using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Kingmaker.Blueprints;
using Newtonsoft.Json.Linq;
using System.IO;
class Check{
static int Main(string[] args){
try{
var asm=Assembly.Load("HeroesEquipmentMod");var t=asm.GetType("Resonance");var flags=BindingFlags.NonPublic|BindingFlags.Static;string path=Path.GetFullPath("package/HeroesEquipmentMod");
t.GetMethod("Load",flags).Invoke(null,new object[]{path});
foreach(var m in new[]{"HeroesEquipmentMod","HeroesEquipmentExpansion"}){
var def=asm.GetType(m+".ModData");object o=def.GetMethod("Load").Invoke(null,new object[]{path+(m.EndsWith("Mod")?"":"/Expansion")});
foreach(var k in new[]{"Items","BlueprintFiles","Loc","Vendors","Mechanics"})Console.WriteLine(m+" "+k+" "+((ICollection)def.GetField(k).GetValue(o)).Count);
}
var data=JObject.Parse(File.ReadAllText(path+"/data/resonance.json"));
var ids=data["items"].Select(i=>BlueprintGuid.Parse((string)i["id"])).ToArray();
var count=t.GetMethod("Count",flags);
foreach(var c in JArray.Parse(File.ReadAllText("tests.json"))){
var gear=new HashSet<BlueprintGuid>(c["items"].Select(x=>ids[(int)x-1]));
int[] v=(int[])count.Invoke(null,new object[]{gear});string line=string.Join(",",v);
if(line!=(string)c["expect"])throw new Exception("failed "+c["name"]+" actual "+line+" expected "+c["expect"]);
Console.WriteLine(c["name"]+" "+line);
}
Console.WriteLine("OK");return 0;
}catch(Exception e){Console.WriteLine(e);return 1;}
}}
