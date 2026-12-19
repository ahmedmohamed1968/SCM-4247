
$ErrorActionPreference = "Stop"

# Record current Git commit
$CommitHash = (git rev-parse HEAD).Trim()

if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($CommitHash)) {
    throw "Unable to retrieve Git commit hash"
}

Write-Host "`nGit Commit: $CommitHash" -ForegroundColor Cyan

$ServiceAVersion = "1.0.3"
$ServiceBVersion = "1.0.2"
$Namespace = "scm-4247"

Write-Host "`nSTEP 1: Building .NET solution..." -ForegroundColor Cyan

dotnet build .\SCM-4247.slnx -c Release
if ($LASTEXITCODE -ne 0) {
    throw "Dotnet build failed"
}

Write-Host "`nSTEP 2: Running .NET tests..." -ForegroundColor Cyan

dotnet test .\SCM-4247.slnx -c Release --no-build
if ($LASTEXITCODE -ne 0) {
    throw "Dotnet tests failed"
}

Write-Host "`nSTEP 3: Creating Kubernetes namespace..." -ForegroundColor Cyan

kubectl apply -f .\k8s\namespace.yaml
if ($LASTEXITCODE -ne 0) {
    throw "Namespace creation failed"
}

Write-Host "`nSTEP 4: Loading JWT key from .env..." -ForegroundColor Cyan

if (-not (Test-Path .\.env)) {
    throw ".env file not found"
}

$jwtLine = Get-Content .\.env |
    Where-Object { $_ -match '^JWT_KEY=.+$' } |
    Select-Object -First 1

if (-not $jwtLine) {
    throw "JWT_KEY is missing from .env"
}

$jwtKey = $jwtLine.Substring(8).Trim('"')

if ([string]::IsNullOrWhiteSpace($jwtKey)) {
    throw "JWT_KEY is empty"
}

Write-Host "`nSTEP 5: Creating or updating Kubernetes JWT Secret..." -ForegroundColor Cyan

$secretYaml = & kubectl create secret generic scm-4247-jwt `
    -n $Namespace `
    --from-literal "Jwt__Key=$jwtKey" `
    --dry-run=client -o yaml

if ($LASTEXITCODE -ne 0) {
    throw "JWT Secret generation failed"
}

$secretYaml | kubectl apply -f -
if ($LASTEXITCODE -ne 0) {
    throw "JWT Secret apply failed"
}

$jwtKey = $null
$jwtLine = $null
$secretYaml = $null

Write-Host "`nSTEP 6: Building Docker images..." -ForegroundColor Cyan

docker build -f .\ServiceA\Dockerfile -t "scm-4247-servicea:$ServiceAVersion" .
if ($LASTEXITCODE -ne 0) {
    throw "ServiceA Docker build failed"
}

docker build -f .\ServiceB\Dockerfile -t "scm-4247-serviceb:$ServiceBVersion" .
if ($LASTEXITCODE -ne 0) {
    throw "ServiceB Docker build failed"
}

Write-Host "`nSTEP 7: Updating Kubernetes image versions..." -ForegroundColor Cyan

$serviceAPath = ".\k8s\servicea.yaml"
$serviceBPath = ".\k8s\serviceb.yaml"

$serviceAContent = Get-Content $serviceAPath -Raw
$serviceBContent = Get-Content $serviceBPath -Raw

$patternA = 'image:\s*scm-4247-servicea:[^\s]+'
$patternB = 'image:\s*scm-4247-serviceb:[^\s]+'

if ([regex]::Matches($serviceAContent, $patternA).Count -ne 1) {
    throw "Could not find exactly one ServiceA image entry"
}

if ([regex]::Matches($serviceBContent, $patternB).Count -ne 1) {
    throw "Could not find exactly one ServiceB image entry"
}

$serviceAContent = [regex]::Replace(
    $serviceAContent,
    $patternA,
    "image: scm-4247-servicea:$ServiceAVersion"
)

$serviceBContent = [regex]::Replace(
    $serviceBContent,
    $patternB,
    "image: scm-4247-serviceb:$ServiceBVersion"
)

$utf8 = New-Object System.Text.UTF8Encoding($false)

[System.IO.File]::WriteAllText(
    (Resolve-Path $serviceAPath),
    $serviceAContent,
    $utf8
)

[System.IO.File]::WriteAllText(
    (Resolve-Path $serviceBPath),
    $serviceBContent,
    $utf8
)

Write-Host "`nSTEP 8: Applying Kubernetes services..." -ForegroundColor Cyan

kubectl apply -f $serviceBPath
if ($LASTEXITCODE -ne 0) {
    throw "ServiceB Kubernetes apply failed"
}

kubectl apply -f $serviceAPath
if ($LASTEXITCODE -ne 0) {
    throw "ServiceA Kubernetes apply failed"
}

Write-Host "`nSTEP 9: Restarting Kubernetes deployments..." -ForegroundColor Cyan

kubectl rollout restart deployment/serviceb -n $Namespace
if ($LASTEXITCODE -ne 0) {
    throw "ServiceB restart failed"
}

kubectl rollout restart deployment/servicea -n $Namespace
if ($LASTEXITCODE -ne 0) {
    throw "ServiceA restart failed"
}

Write-Host "`nSTEP 10: Waiting for deployments..." -ForegroundColor Cyan

kubectl rollout status deployment/serviceb -n $Namespace
if ($LASTEXITCODE -ne 0) {
    throw "ServiceB rollout failed"
}

kubectl rollout status deployment/servicea -n $Namespace
if ($LASTEXITCODE -ne 0) {
    throw "ServiceA rollout failed"
}

Write-Host "`nDeployment completed successfully!" -ForegroundColor Green

Write-Host "`nGit Commit Used: $CommitHash" -ForegroundColor Cyan

Write-Host "`nFinal Deployment Status:" -ForegroundColor Cyan
kubectl get deployments -n $Namespace

Write-Host "`nFinal Pods Status:" -ForegroundColor Cyan
kubectl get pods -n $Namespace
