param(
    [string]$BaseUrl = 'http://localhost:5000',
    [string]$Email = 'teacher@eduplatform.local',
    [string]$Password = 'Parola123!'
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8

function Invoke-Json {
    param([string]$Url, [string]$Body, [hashtable]$Headers = @{})

    $bytes = [Text.Encoding]::UTF8.GetBytes($Body)
    $response = Invoke-WebRequest -Method Post -Uri $Url -Headers $Headers `
        -ContentType 'application/json; charset=utf-8' -Body $bytes -UseBasicParsing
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

function Invoke-Question {
    param([string]$Token, [string]$Question)

    Write-Host ''
    Write-Host "ВЪПРОС: $Question" -ForegroundColor Yellow
    Write-Host ''

    $body = @{ question = $Question } | ConvertTo-Json -Compress
    $answer = Invoke-Json -Url "$BaseUrl/api/v1/assistant/ask" -Body $body `
        -Headers @{ Authorization = "Bearer $Token" }

    Write-Host $answer.text
    Write-Host ''
    Write-Host 'ИЗТОЧНИЦИ (от качените материали):' -ForegroundColor Green

    if ($answer.sources.Count -eq 0) {
        Write-Host '  (няма)'
        return
    }

    foreach ($source in $answer.sources) {
        $page = if ($null -ne $source.pageNumber) { ", стр. $($source.pageNumber)" } else { '' }
        Write-Host "  - $($source.materialTitle)$page"
    }
}

Write-Heading '1. Какво има в базата: материали, парчета, вектори'

docker exec eduplatform-postgres psql -U eduplatform -d eduplatform -c @'
SELECT count(DISTINCT material_id) AS materiali,
       count(*) AS parcheta,
       count(embedding) AS s_vektori
FROM intelligence.material_chunks;
'@

Write-Heading '2. Влизане в платформата'

$login = @{ email = $Email; password = $Password } | ConvertTo-Json -Compress
$token = (Invoke-Json -Url "$BaseUrl/api/v1/auth/login" -Body $login).accessToken
Write-Host "Влязох като $Email" -ForegroundColor Green

Write-Heading '3. Въпрос, чийто отговор е в материалите'

Invoke-Question -Token $token -Question 'Каква е разликата между blocking и non-blocking модела?'

Write-Heading '4. Въпрос извън материалите: системата не измисля'

Invoke-Question -Token $token -Question 'Кой е първият български космонавт и през коя година лети?'

Write-Host ''
Write-Host 'Край на демото.' -ForegroundColor Cyan
Write-Host ''
