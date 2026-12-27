param([string]$Bin=(Join-Path (Split-Path $PSScriptRoot -Parent) 'bin'),
      [string]$Output=(Join-Path $Bin 'trust.json'))
$ErrorActionPreference='Stop'
$tool=Get-Command signtool.exe -ErrorAction SilentlyContinue |Select-Object -First 1
if(!$tool){
    $kits=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Windows Kits\10\bin'
    $tool=Get-ChildItem -Path "$kits\*\x64\signtool.exe" -ErrorAction SilentlyContinue |Sort-Object FullName -Descending|Select-Object -First 1
}
$pin=[regex]::Match([IO.File]::ReadAllText((Join-Path (Split-Path $PSScriptRoot -Parent) 'src\Signature.cs')),'Fingerprint="([0-9A-F]{64})"').Groups[1].Value
$report=foreach($name in 'Winjoshzeld.exe','Winjoshzeld-Setup.exe'){
    $file=Join-Path $Bin $name
    $sig=Get-AuthenticodeSignature -LiteralPath $file
    $cert=$sig.SignerCertificate
    $result=$false
    $chain=[System.Security.Cryptography.X509Certificates.X509Chain]::new()
    $chain.ChainPolicy.RevocationMode='Online'
    $chain.ChainPolicy.RevocationFlag='ExcludeRoot'
    $chain.ChainPolicy.UrlRetrievalTimeout=[TimeSpan]::FromSeconds(12)
    $null=$chain.ChainPolicy.ApplicationPolicy.Add([System.Security.Cryptography.Oid]::new('1.3.6.1.5.5.7.3.3'))
    $fp=$null
    if($cert){
        $result=$chain.Build($cert)
        $digest=[Security.Cryptography.SHA256]::Create()
        try{$fp=[BitConverter]::ToString($digest.ComputeHash($cert.RawData)).Replace('-','')}finally{$digest.Dispose()}
    }
    $verify=$null
    if($tool){
        $exe=if($tool.Source){$tool.Source}else{$tool.FullName}
        $proc=Start-Process -FilePath $exe -ArgumentList ('verify /pa /all /v "'+$file+'"') -WindowStyle Hidden -PassThru -Wait -RedirectStandardOutput "$Output.$name.txt" -RedirectStandardError "$Output.$name.err.txt"
        $verify=$proc.ExitCode
    }
    [pscustomobject]@{
        File=$name; Version=(Get-Item -LiteralPath $file).VersionInfo.FileVersion
        SHA256=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
        Publisher=$cert.Subject; Issuer=$cert.Issuer; CertificateSHA256=$fp
        Pinned=($cert -and $fp -eq $pin); WindowsStatus=$sig.Status.ToString()
        Message=$sig.StatusMessage; ChainValid=$result
        ValidFrom=$(if($cert){$cert.NotBefore.ToString('o')})
        ValidUntil=$(if($cert){$cert.NotAfter.ToString('o')})
        Chain=@($chain.ChainElements|ForEach-Object {$_.Certificate.Subject})
        ChainErrors=@($chain.ChainStatus|ForEach-Object {$_.Status.ToString()})
        Revocation=$(if(!$cert){'Unsigned'}elseif($cert.Subject -eq $cert.Issuer){'Self-issued, no independent revocation confirmation'}else{'Online, exclude root'})
        Timestamp=$sig.TimeStamperCertificate.Subject;SignToolInstalled=[bool]$tool;SignToolExit=$verify
        PublicTrust=($result -and $sig.Status -eq 'Valid' -and $null -ne $sig.TimeStamperCertificate -and (!$tool -or $verify -eq 0) -and $cert.Subject -ne $cert.Issuer)
    }
    $chain.Dispose()
}
$report|ConvertTo-Json -Depth 5|Set-Content -LiteralPath $Output -Encoding UTF8
$report|Format-Table File,Version,Pinned,WindowsStatus,ChainValid,PublicTrust
if(@($report|Where-Object {!$_.PublicTrust}).Count){throw 'Public distribution blocked. See trust report.'}
