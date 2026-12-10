<#
Görsel karşılaştırma: öz testin ürettiği PNG'leri referans setle karşılaştırır.
  -Test       : --self-test çıktı klasörü
  -Referans   : referans PNG klasörü (varsayılan docs/gorsel-referans)
  -Guncelle   : referansları bu çıktıyla değiştirir (bilinçli görünüm değişikliğinden sonra)
Bir görüntüde piksellerin %Esik'inden fazlası (kanal başına Tolerans'tan büyük farkla) değişirse ya da boyut değişirse
başarısız sayılır; fark görüntüsü Test klasöründeki "farklar" altına yazılır. Saat gibi zamana bağlı görüntüler atlanır.
#>
param(
    [Parameter(Mandatory)][string]$Test,
    [string]$Referans = (Join-Path $PSScriptRoot '..\docs\gorsel-referans'),
    [double]$Esik = 1.0,
    [int]$Tolerans = 40,
    [switch]$Guncelle
)
$ErrorActionPreference = 'Stop'

# Zamana, canlı sisteme ya da rastgeleliğe bağlı görüntüler (her çalıştırmada değişir).
$atla = @(
    'kiyan-zaman.png', 'kiyan-geri-sayim.png', 'kiyan-buyuk-saat.png', 'kiyan-noktali-saat.png', 'kiyan-klasik-saat.png',
    'kiyan-medya-saati.png', 'kiyan-karsilama.png', 'kiyan-masaustu-saat-*.png', 'kiyan-arkadas-*.png', 'kiyan-bosta-pil.png',
    'kiyan-pil-halkasi.png', 'kiyan-gorev-cubugu.png', 'kiyan-ses-gostergesi.png', 'kiyan-eq-ilerleme.png',
    'kiyan-pano.png', 'kiyan-ses.png',  # gerçek pano geçmişi ve canlı ses oturumları
    'kiyan-olcek-115.png'  # kalan süre ve ekolayzer o anki konuma göre
)

if (-not ('GorselFark' -as [type])) {
    Add-Type -AssemblyName PresentationCore, WindowsBase
    Add-Type -TypeDefinition @"
using System;
public static class GorselFark {
    // px/py: BGRA baytları. Dönüş: değişen piksel sayısı; outp: değişenler kırmızı, kalanı soluk gri.
    public static long Say(byte[] px, byte[] py, int tol, byte[] outp) {
        long diff = 0;
        for (int i = 0; i < px.Length; i += 4) {
            bool d = false;
            for (int c = 0; c < 4; c++) if (Math.Abs(px[i + c] - py[i + c]) > tol) { d = true; break; }
            if (d) { diff++; outp[i] = 0; outp[i + 1] = 0; outp[i + 2] = 255; outp[i + 3] = 255; }
            else { byte g = (byte)((px[i] + px[i + 1] + px[i + 2]) / 9); outp[i] = g; outp[i + 1] = g; outp[i + 2] = g; outp[i + 3] = 255; }
        }
        return diff;
    }
}
"@
}

function Oku([string]$yol) {
    $s = [IO.File]::OpenRead($yol)
    try {
        $kare = [Windows.Media.Imaging.BitmapDecoder]::Create($s, 'PreservePixelFormat', 'OnLoad').Frames[0]
        $b = New-Object Windows.Media.Imaging.FormatConvertedBitmap $kare, ([Windows.Media.PixelFormats]::Bgra32), $null, 0
        $bayt = New-Object byte[] ($b.PixelWidth * $b.PixelHeight * 4)
        $b.CopyPixels($bayt, $b.PixelWidth * 4, 0)
        [pscustomobject]@{ G = $b.PixelWidth; Y = $b.PixelHeight; Bayt = $bayt }
    } finally { $s.Dispose() }
}

function Karsilastir([string]$a, [string]$b, [int]$tol, [string]$farkYolu) {
    $x = Oku $a; $y = Oku $b
    if ($x.G -ne $y.G -or $x.Y -ne $y.Y) { return -1 }
    $outp = New-Object byte[] $x.Bayt.Length
    $diff = [GorselFark]::Say($x.Bayt, $y.Bayt, $tol, $outp)
    if ($diff -gt 0) {
        $bmp = [Windows.Media.Imaging.BitmapSource]::Create($x.G, $x.Y, 96, 96, [Windows.Media.PixelFormats]::Bgra32, $null, $outp, $x.G * 4)
        $enc = New-Object Windows.Media.Imaging.PngBitmapEncoder; $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
        $o = [IO.File]::Create($farkYolu); try { $enc.Save($o) } finally { $o.Dispose() }
    }
    100.0 * $diff / ($x.G * $x.Y)
}

function Atlanir([string]$ad) { foreach ($k in $atla) { if ($ad -like $k) { return $true } }; return $false }

$pngler = Get-ChildItem $Test -Filter 'kiyan-*.png' | Where-Object { -not (Atlanir $_.Name) } | Sort-Object Name
if ($Guncelle) {
    New-Item -ItemType Directory -Force $Referans | Out-Null
    Get-ChildItem $Referans -Filter '*.png' | Remove-Item
    $pngler | Copy-Item -Destination $Referans
    "Referans güncellendi: $($pngler.Count) görüntü → $Referans"
    exit 0
}

$farkKlasor = Join-Path $Test 'farklar'
New-Item -ItemType Directory -Force $farkKlasor | Out-Null
$hata = 0; $tamam = 0
foreach ($p in $pngler) {
    $ref = Join-Path $Referans $p.Name
    if (-not (Test-Path $ref)) { "YENİ      $($p.Name) (referansı yok)"; continue }
    $pct = Karsilastir $ref $p.FullName $Tolerans (Join-Path $farkKlasor $p.Name)
    if ($pct -lt 0) { "BOYUT     $($p.Name)"; $hata++ }
    elseif ($pct -gt $Esik) { "FARKLI    $($p.Name) %{0:N2}" -f $pct; $hata++ }
    else { $tamam++ }
}
foreach ($r in Get-ChildItem $Referans -Filter '*.png') {
    if (-not (Test-Path (Join-Path $Test $r.Name))) { "EKSİK     $($r.Name) (öz test üretmedi)"; $hata++ }
}
"Görsel karşılaştırma: $tamam aynı, $hata farklı/eksik (eşik %$Esik, tolerans $Tolerans)."
if ($hata -gt 0) { "Fark görüntüleri: $farkKlasor"; exit 1 }
