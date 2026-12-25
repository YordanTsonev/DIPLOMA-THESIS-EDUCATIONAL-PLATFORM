param(
    [string]$BaseUrl = 'http://localhost:5000',
    [string]$Email = 'teacher@eduplatform.local',
    [string]$Password = 'Parola123!',
    [string]$MaterialId = ''
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8

function Invoke-Api {
    param([string]$Url, [string]$Body = '', [hashtable]$Headers = @{})

    $arguments = @{
        Method          = 'Post'
        Uri             = $Url
        Headers         = $Headers
        ContentType     = 'application/json; charset=utf-8'
        UseBasicParsing = $true
    }

    if ($Body -ne '') {
        $arguments['Body'] = [Text.Encoding]::UTF8.GetBytes($Body)
    }

    $response = Invoke-WebRequest @arguments
    $text = [Text.Encoding]::UTF8.GetString($response.RawContentStream.ToArray())
    return $text | ConvertFrom-Json
}

function Write-Heading {
    param([string]$Text)
    Write-Host ''
    Write-Host ('=' * 70) -ForegroundColor DarkGray
    Write-Host "  $Text" -ForegroundColor Cyan
    Write-Host ('=' * 70) -ForegroundColor DarkGray
}

Write-Heading '1. Какво е индексирано в базата'

docker exec eduplatform-postgres psql -U eduplatform -d eduplatform -c @'
SELECT count(DISTINCT material_id) AS materiali,
       count(*) AS parcheta,
       count(embedding) AS s_vektori
FROM intelligence.material_chunks;
'@

Write-Heading '2. Влизане в платформата'

$login = @{ email = $Email; password = $Password } | ConvertTo-Json -Compress
$token = (Invoke-Api -Url "$BaseUrl/api/v1/auth/login" -Body $login).accessToken
$headers = @{ Authorization = "Bearer $token" }
Write-Host "Влязох като $Email" -ForegroundColor Green

Write-Heading '3. Кой материал да бъде обобщен'

if ($MaterialId -eq '') {
    $MaterialId = docker exec eduplatform-postgres psql -U eduplatform -d eduplatform -tAc @'
SELECT material_id
FROM intelligence.material_chunks
GROUP BY material_id
ORDER BY count(*) DESC
LIMIT 1;
'@
    $MaterialId = $MaterialId.Trim()
}

Write-Host "Материал: $MaterialId"

Write-Heading '4. Обобщение, направено само от текста на материала'

Write-Host 'Чета материала и го обобщавам...' -ForegroundColor DarkGray

$started = Get-Date
$summary = Invoke-Api -Url "$BaseUrl/api/v1/assistant/materials/$MaterialId/summary" -Headers $headers
$seconds = [math]::Round(((Get-Date) - $started).TotalSeconds, 1)

Write-Host ''
Write-Host "ФАЙЛ: $($summary.title)" -ForegroundColor Yellow
Write-Host "СТРАНИЦИ: $($summary.pageCount)   ЗНАЦИ В ОБОБЩЕНИЕТО: $($summary.text.Length)   ВРЕМЕ: $seconds сек." -ForegroundColor DarkGray
Write-Host ''
Write-Host $summary.text

Write-Host ''
Write-Host 'Край на демото.' -ForegroundColor Cyan
Write-Host ''
