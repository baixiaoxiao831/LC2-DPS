param([string]$Core="$env:LC2_GAME_DIR/BepInEx/core",[string]$Dll=$env:LC2_PLUGIN)
$ErrorActionPreference='Stop'
[void][Reflection.Assembly]::LoadFrom((Resolve-Path "$Core/Mono.Cecil.dll").Path)
$assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($Dll)
try {
    # Match the ClassInjector instance-method filter on the compiled DLL,
    # including private methods generated for local functions.
    $panel=$assembly.MainModule.GetType('LC2Dps.Panel')
    if($panel.BaseType.FullName -ne 'UnityEngine.MonoBehaviour'){throw 'Panel missing'}
    $callbacks=@('Awake','Start','Update','LateUpdate','OnGUI','OnApplicationQuit','OnDestroy')
    $exposed=@($panel.Methods | Where-Object {
        !$_.IsStatic -and !$_.IsConstructor -and $_.Name -ne 'Finalize' -and
        'Il2CppInterop.Runtime.Attributes.HideFromIl2CppAttribute' -notin $_.CustomAttributes.AttributeType.FullName
    })
    $invalid=@($exposed | Where-Object {
        $_.Name -cnotin $callbacks -or $_.ReturnType.FullName -ne 'System.Void' -or $_.HasParameters -or $_.HasGenericParameters
    })
    if($invalid.Count){throw "Unexpected Panel methods exposed to IL2CPP: $($invalid.FullName -join ', ')"}
    if(Compare-Object -CaseSensitive $callbacks $exposed.Name){throw 'Missing or duplicate Unity callbacks'}
    "PASS Panel exposes only $($exposed.Count) parameterless Unity callbacks, no managed closure parameters"
} finally {$assembly.Dispose()}
