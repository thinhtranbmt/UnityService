# Module asmdef rule

Every module asmdef MUST compile only when the module is enabled AND its SDK is present:

```json
{
  "name": "UnityService.Module.X",
  "references": ["UnityService.Runtime", "<sdk assemblies>"],
  "defineConstraints": ["US_X", "US_HAS_X"],
  "versionDefines": [{ "name": "<sdk package name>", "expression": "0.0.0", "define": "US_HAS_X" }]
}
```

SDKs without a UPM package (Facebook .unitypackage, internal iCloud) use `defineConstraints: ["US_X"]` only.
