param([string]$Managed, [string[]]$Source)
$stream=[IO.File]::OpenRead("$Managed/Assembly-CSharp.dll")
$pe=[System.Reflection.PortableExecutable.PEReader]::new($stream)
try {
  $md=[System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
  $targets=@{}
  foreach($match in [regex]::Matches(((Get-Content -LiteralPath $Source -Raw) -join [Environment]::NewLine),'HarmonyPatch\(typeof\((\w+)\),\s*"(\w+)"\)')){
      $targets[$match.Groups[1].Value+'.'+$match.Groups[2].Value]=0
  }
  foreach($id in $md.TypeDefinitions){
      $t=$md.GetTypeDefinition($id)
      $name=$md.GetString($t.Name)
      if($targets.Keys -like "$name.*"){
          foreach($m in $t.GetMethods()){
              $method=$md.GetMethodDefinition($m)
              $k="$name."+$md.GetString($method.Name)
              if($targets.ContainsKey($k) -and $method.RelativeVirtualAddress -ne 0){$targets[$k]++}
          }
      }
  }
  if(!$targets.Count){throw 'No patch targets'}
  foreach($key in $targets.Keys){if($targets[$key] -ne 1){throw "Missing or ambiguous: $key"}}
  "Verified $($targets.Count) unique managed method bodies"
} finally {$pe.Dispose();$stream.Dispose()}
