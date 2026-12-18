
$ErrorActionPreference = "Stop"

$Version = "1.0.1"
$Namespace = "scm-4247"

Write-Host "`nSTEP 1: Building .NET solution..." -ForegroundColor Cyan

dotnet build .\SCM-4247.slnx -c Release

if ($LASTEXITCODE -ne 0) {
    throw "Dotnet build failed"
}

Write-Host "`nSTEP 2: Building Docker images..." -ForegroundColor Cyan

docker build -f .\ServiceA\Dockerfile -t "scm-4247-servicea:$Version" .
if ($LASTEXITCODE -ne 0) {
    throw "ServiceA Docker build failed"
}

docker build -f .\ServiceB\Dockerfile -t "scm-4247-serviceb:$Version" .
if ($LASTEXITCODE -ne 0) {
    throw "ServiceB Docker build failed"
}

Write-Host "`nSTEP 3: Updating Kubernetes image versions..." -ForegroundColor Cyan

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
    "image: scm-4247-servicea:$Version"
)

$serviceBContent = [regex]::Replace(
    $serviceBContent,
    $patternB,
    "image: scm-4247-serviceb:$Version"
)

Set-Content -Path $serviceAPath -Value $serviceAContent -Encoding UTF8
Set-Content -Path $serviceBPath -Value $serviceBContent -Encoding UTF8

Write-Host "`nSTEP 4: Applying Kubernetes manifests..." -ForegroundColor Cyan

kubectl apply -f .\k8s\serviceb.yaml
if ($LASTEXITCODE -ne 0) {
    throw "ServiceB Kubernetes apply failed"
}

kubectl apply -f .\k8s\servicea.yaml
if ($LASTEXITCODE -ne 0) {
    throw "ServiceA Kubernetes apply failed"
}

Write-Host "`nSTEP 5: Waiting for deployments..." -ForegroundColor Cyan

kubectl rollout status deployment/serviceb -n $Namespace
if ($LASTEXITCODE -ne 0) {
    throw "ServiceB rollout failed"
}

kubectl rollout status deployment/servicea -n $Namespace
if ($LASTEXITCODE -ne 0) {
    throw "ServiceA rollout failed"
}

Write-Host "`nDeployment completed successfully!" -ForegroundColor Green

kubectl get deployments -n $Namespace
kubectl get pods -n $Namespace
