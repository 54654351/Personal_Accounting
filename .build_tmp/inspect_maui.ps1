Add-Type -AssemblyName System.Reflection.Metadata
$dir = "$env:USERPROFILE\.nuget\packages\microsoft.maui.controls.core\9.0.120\lib\net9.0"
$asm = [System.Reflection.Assembly]::LoadFile((Join-Path $dir 'Microsoft.Maui.Controls.dll'))
$page = $asm.GetType('Microsoft.Maui.Controls.Page')
"Page found: $($null -ne $page)"
if ($page) {
    $props = $page.GetProperties([System.Reflection.BindingFlags]::Public -bor [System.Reflection.BindingFlags]::Instance)
    "Content: " + (($props | Where-Object Name -eq 'Content') | ForEach-Object { $_.PropertyType.Name })
    "Properties: " + (($props | Where-Object Name -eq 'Properties') | ForEach-Object { $_.PropertyType.Name })
}
$brush = $asm.GetType('Microsoft.Maui.Controls.ImageBrush')
"ImageBrush public: $($brush.IsPublic)"
$flex = $asm.GetType('Microsoft.Maui.Controls.FlexLayout')
$wrapProp = $flex.GetProperty('Wrap')
"FlexLayout.Wrap type: $($wrapProp.PropertyType.FullName)"
$fp = $asm.GetType('Microsoft.Maui.Storage.FilePicker')
"FilePicker methods: " + (($fp.GetMethods() | Where-Object { $_.Name -like 'Pick*' } | ForEach-Object { $_.Name + '(' + (($_.GetParameters()|ForEach-Object{$_.ParameterType.Name}) -join ',') + ')' }) -join ' ; ')
