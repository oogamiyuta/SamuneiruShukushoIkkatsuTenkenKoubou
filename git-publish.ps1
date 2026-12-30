$ErrorActionPreference = 'Stop'
$root = 'G:\source\SamuneiruShukushoIkkatsuTenkenKoubou'
Set-Location $root
Remove-Item "$root\build-selftest.ps1" -Force -ErrorAction SilentlyContinue
git init -b main
git add -A
git -c user.name='oogamiyuta' -c user.email='oogamiyuta@users.noreply.github.com' commit -m 'Initial commit: thumbnail batch resize inspection tool v1.0.0'
git log --oneline
gh repo create oogamiyuta/SamuneiruShukushoIkkatsuTenkenKoubou --public --source . --push --description 'Thumbnail batch resize and inspection tool (VB.NET WinForms)'
Write-Output 'PUBLISH_DONE'
git status --short
