using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("UnityService.Tests.Editor")]
[assembly: InternalsVisibleTo("UnityService.Editor")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("UnityService.Module.AdMob")]
[assembly: UnityEngine.Scripting.AlwaysLinkAssembly] // auto-initializes even if the game never references it
