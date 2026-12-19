
$ErrorActionPreference = "Stop"

if ($env:SCM_BASE_URL) {
    $BaseUrl = $env:SCM_BASE_URL.TrimEnd("/")
}
else {
    $BaseUrl = "http://127.0.0.1:5098"
}

$TestCount = 0

# ========================================
# HELPER FUNCTIONS
# ========================================

function Write-Pass {
    param([string]$Message)

    $script:TestCount++
    Write-Host "PASS: $Message" -ForegroundColor Green
}

function Get-StatusCode {
    param($ErrorRecord)

    if ($null -ne $ErrorRecord.Exception.Response) {
        return [int]$ErrorRecord.Exception.Response.StatusCode
    }

    return 0
}

function Test-ExpectedStatus {
    param(
        [string]$Uri,
        [string]$Method,
        [int]$ExpectedStatus,
        [hashtable]$Headers,
        [string]$Body
    )

    $params = @{
        Uri = $Uri
        Method = $Method
        ErrorAction = "Stop"
        UseBasicParsing = $true
    }

    if ($Headers) {
        $params.Headers = $Headers
    }

    if ($PSBoundParameters.ContainsKey("Body") -and $null -ne $Body) {
        $params.Body = $Body
        $params.ContentType = "application/json"
    }

    $status = 0

    try {
        $response = Invoke-WebRequest @params
        $status = [int]$response.StatusCode
    }
    catch {
        $status = Get-StatusCode $_

        if ($status -eq 0) {
            throw
        }
    }

    if ($status -ne $ExpectedStatus) {
        throw "Expected HTTP $ExpectedStatus but received HTTP $status for $Uri"
    }

    return $status
}

function New-TestId {
    param([string]$Prefix)

    return $Prefix + "-" + [guid]::NewGuid().ToString("N").Substring(0, 10)
}

function Get-Availability {
    param(
        [string]$ResourceId,
        [hashtable]$Headers
    )

    return Invoke-RestMethod `
        -Uri "$BaseUrl/api/inventory/$ResourceId" `
        -Method Get `
        -Headers $Headers
}

function Send-SoapRequest {
    param([string]$ResourceId)

    $soapBody = @"
<?xml version="1.0" encoding="utf-8"?>
<soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/" xmlns:tem="http://tempuri.org/">
    <soap:Header />
    <soap:Body>
        <tem:GetAvailability>
            <tem:resourceId>$ResourceId</tem:resourceId>
        </tem:GetAvailability>
    </soap:Body>
</soap:Envelope>
"@

    return Invoke-WebRequest `
        -Uri "$BaseUrl/AvailabilityService.asmx" `
        -Method Post `
        -ContentType "text/xml; charset=utf-8" `
        -Headers @{
            SOAPAction = '"http://tempuri.org/IAvailabilitySoapService/GetAvailability"'
        } `
        -Body $soapBody `
        -UseBasicParsing `
        -ErrorAction Stop
}

function Receive-WebSocketMessage {
    param(
        [System.Net.WebSockets.ClientWebSocket]$Socket,
        [System.Threading.CancellationToken]$CancellationToken
    )

    $memoryStream = New-Object System.IO.MemoryStream
    $buffer = New-Object byte[] 4096

    try {
        do {
            $segment = [System.ArraySegment[byte]]::new($buffer)

            $result = $Socket.ReceiveAsync(
                $segment,
                $CancellationToken
            ).GetAwaiter().GetResult()

            if ($result.MessageType -eq [System.Net.WebSockets.WebSocketMessageType]::Close) {
                throw "WebSocket closed before the expected message arrived"
            }

            $memoryStream.Write($buffer, 0, $result.Count)

        } while (-not $result.EndOfMessage)

        return [System.Text.Encoding]::UTF8.GetString(
            $memoryStream.ToArray()
        )
    }
    finally {
        $memoryStream.Dispose()
    }
}


# ========================================
# START TESTS
# ========================================

Write-Host "`n========================================" -ForegroundColor Cyan
Write-Host "SCM-4247 INTEGRATION TESTS" -ForegroundColor Cyan
Write-Host "Base URL: $BaseUrl" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan


# ========================================
# TEST 1: ADMIN LOGIN
# ========================================

Write-Host "`nTEST 1: Admin login" -ForegroundColor Cyan

$loginBody = @{
    username = "admin"
    password = "admin123"
} | ConvertTo-Json

$login = Invoke-RestMethod `
    -Uri "$BaseUrl/api/auth/login" `
    -Method Post `
    -ContentType "application/json" `
    -Body $loginBody

if ($login.role -ne "Admin" -or
    [string]::IsNullOrWhiteSpace($login.token)) {
    throw "Admin login failed"
}

$headers = @{
    Authorization = "Bearer $($login.token)"
}

Write-Pass "Admin login"


# ========================================
# PREPARE INVENTORY
# ========================================

Write-Host "`nPreparing inventory..." -ForegroundColor Yellow

$initialReset = Invoke-RestMethod `
    -Uri "$BaseUrl/api/inventory/reset" `
    -Method Post `
    -Headers $headers

if (-not $initialReset.success) {
    throw "Unable to prepare inventory"
}

Write-Host "Inventory reset completed." -ForegroundColor Green


# ========================================
# TEST 2: NO JWT
# ========================================

Write-Host "`nTEST 2: Reject request without JWT" -ForegroundColor Cyan

Test-ExpectedStatus `
    -Uri "$BaseUrl/api/transactions" `
    -Method Get `
    -ExpectedStatus 401 | Out-Null

Write-Pass "Request without JWT rejected with 401"


# ========================================
# TEST 3: INVALID JWT
# ========================================

Write-Host "`nTEST 3: Reject invalid JWT" -ForegroundColor Cyan

$invalidHeaders = @{
    Authorization = "Bearer invalid.jwt.token"
}

Test-ExpectedStatus `
    -Uri "$BaseUrl/api/transactions" `
    -Method Get `
    -Headers $invalidHeaders `
    -ExpectedStatus 401 | Out-Null

Write-Pass "Invalid JWT rejected with 401"


# ========================================
# TEST 4: NORMAL USER FORBIDDEN
# ========================================

Write-Host "`nTEST 4: Reject inventory reservation for normal user" -ForegroundColor Cyan

$userLoginBody = @{
    username = "user"
    password = "user123"
} | ConvertTo-Json

$userLogin = Invoke-RestMethod `
    -Uri "$BaseUrl/api/auth/login" `
    -Method Post `
    -ContentType "application/json" `
    -Body $userLoginBody

if ($userLogin.role -ne "User") {
    throw "Normal user login failed"
}

$userHeaders = @{
    Authorization = "Bearer $($userLogin.token)"
}

$userReservationBody = @{
    transactionId = New-TestId "USER"
    resourceId = "4247-R1"
    quantity = 1
} | ConvertTo-Json

Test-ExpectedStatus `
    -Uri "$BaseUrl/api/inventory/reserve" `
    -Method Post `
    -Headers $userHeaders `
    -Body $userReservationBody `
    -ExpectedStatus 403 | Out-Null

Write-Pass "Normal user rejected with 403"


# ========================================
# TEST 5: R1 MINIMUM CAPACITY RULE
# ========================================

Write-Host "`nTEST 5: Enforce R1 minimum remaining capacity" -ForegroundColor Cyan

$r1Before = Get-Availability -ResourceId "4247-R1" -Headers $headers

$minimumRuleBody = @{
    transactionId = New-TestId "MINIMUM"
    resourceId = "4247-R1"
    quantity = 4266
} | ConvertTo-Json

Test-ExpectedStatus `
    -Uri "$BaseUrl/api/inventory/reserve" `
    -Method Post `
    -Headers $headers `
    -Body $minimumRuleBody `
    -ExpectedStatus 400 | Out-Null

$r1After = Get-Availability -ResourceId "4247-R1" -Headers $headers

if ($r1After.remaining -ne $r1Before.remaining) {
    throw "R1 minimum capacity rule failed: inventory was changed"
}

if ($r1After.remaining -lt 2) {
    throw "R1 remaining capacity is below the required minimum"
}

Write-Pass "R1 cannot be reserved below 2 remaining units"


# ========================================
# TEST 6: INSUFFICIENT CAPACITY
# ========================================

Write-Host "`nTEST 6: Reject reservation exceeding available capacity" -ForegroundColor Cyan

$r2Before = Get-Availability -ResourceId "4247-R2" -Headers $headers

$overflowBody = @{
    transactionId = New-TestId "OVERFLOW"
    resourceId = "4247-R2"
    quantity = 4273
} | ConvertTo-Json

Test-ExpectedStatus `
    -Uri "$BaseUrl/api/inventory/reserve" `
    -Method Post `
    -Headers $headers `
    -Body $overflowBody `
    -ExpectedStatus 400 | Out-Null

$r2After = Get-Availability -ResourceId "4247-R2" -Headers $headers

if ($r2After.remaining -ne $r2Before.remaining) {
    throw "Insufficient capacity test failed: inventory was changed"
}

Write-Pass "Reservation exceeding capacity rejected without changing inventory"


# ========================================
# TEST 7: CREATE TRANSACTION
# ========================================

Write-Host "`nTEST 7: Create transaction through REST and gRPC" -ForegroundColor Cyan

$transactionId = New-TestId "CREATE"

$transactionBody = @{
    transactionId = $transactionId
    resourceId = "4247-R1"
    quantity = 5
} | ConvertTo-Json

$result = Invoke-RestMethod `
    -Uri "$BaseUrl/api/transactions" `
    -Method Post `
    -Headers $headers `
    -ContentType "application/json" `
    -Body $transactionBody

if ($result.status -ne "Active") {
    throw "Transaction creation failed"
}

$availability = Get-Availability -ResourceId "4247-R1" -Headers $headers

if ($availability.remaining -ne 4262) {
    throw "gRPC reservation did not update inventory correctly"
}

Write-Pass "Transaction created and inventory updated through gRPC"


# ========================================
# TEST 8: UPDATE TRANSACTION
# ========================================

Write-Host "`nTEST 8: Update transaction quantity" -ForegroundColor Cyan

$updateBody = @{
    resourceId = "4247-R1"
    quantity = 8
} | ConvertTo-Json

Invoke-RestMethod `
    -Uri "$BaseUrl/api/transactions/$transactionId" `
    -Method Put `
    -Headers $headers `
    -ContentType "application/json" `
    -Body $updateBody | Out-Null

$availability = Get-Availability -ResourceId "4247-R1" -Headers $headers

if ($availability.remaining -ne 4259) {
    throw "Transaction update did not correctly adjust inventory"
}

Write-Pass "Transaction updated and inventory adjusted"


# ========================================
# TEST 9: DELETE TRANSACTION
# ========================================

Write-Host "`nTEST 9: Delete transaction" -ForegroundColor Cyan

Invoke-RestMethod `
    -Uri "$BaseUrl/api/transactions/$transactionId" `
    -Method Delete `
    -Headers $headers | Out-Null

$availability = Get-Availability -ResourceId "4247-R1" -Headers $headers

if ($availability.remaining -ne 4267) {
    throw "Transaction deletion did not release inventory"
}

Write-Pass "Transaction deleted and inventory released"


# ========================================
# TEST 10: SOAP VALID REQUEST
# ========================================

Write-Host "`nTEST 10: SOAP availability request" -ForegroundColor Cyan

$soapResponse = Send-SoapRequest -ResourceId "4247-R1"

if ([int]$soapResponse.StatusCode -ne 200) {
    throw "SOAP availability request failed"
}

if ($soapResponse.Content -notmatch "4267") {
    throw "SOAP response does not contain the expected capacity"
}

Write-Pass "SOAP availability request returned valid response"


# ========================================
# TEST 11: SOAP INVALID RESOURCE
# ========================================

Write-Host "`nTEST 11: SOAP invalid resource" -ForegroundColor Cyan

$invalidSoapBody = @"
<soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/" xmlns:tem="http://tempuri.org/">
    <soap:Body>
        <tem:GetAvailability>
            <tem:resourceId>INVALID-RESOURCE</tem:resourceId>
        </tem:GetAvailability>
    </soap:Body>
</soap:Envelope>
"@

$requestFile = Join-Path $PWD "soap-invalid-request.xml"
$responseFile = Join-Path $PWD "soap-invalid-response.xml"

try {
    [System.IO.File]::WriteAllText(
        $requestFile,
        $invalidSoapBody,
        (New-Object System.Text.UTF8Encoding($false))
    )

    $curlStatus = & curl.exe `
        -sS `
        -o $responseFile `
        -w "%{http_code}" `
        -X POST "$BaseUrl/AvailabilityService.asmx" `
        -H "Content-Type: text/xml; charset=utf-8" `
        -H 'SOAPAction: "http://tempuri.org/IAvailabilitySoapService/GetAvailability"' `
        --data-binary "@$requestFile"

    if ($LASTEXITCODE -ne 0) {
        throw "curl.exe failed while sending SOAP request. Exit code: $LASTEXITCODE"
    }

    $soapFaultStatus = [int](($curlStatus -join "").Trim())

    if (Test-Path $responseFile) {
        $soapFaultContent = [System.IO.File]::ReadAllText($responseFile)
    }
    else {
        $soapFaultContent = ""
    }

    Write-Host "SOAP Fault HTTP Status: $soapFaultStatus" -ForegroundColor Yellow

    if ($soapFaultStatus -ne 500) {
        throw "Expected SOAP HTTP 500 fault, received HTTP $soapFaultStatus"
    }

    if ($soapFaultContent -notmatch "(?i)Invalid\s+resource\s+ID") {
        Write-Host $soapFaultContent
        throw "SOAP fault did not contain the expected invalid resource message"
    }

    Write-Pass "SOAP invalid resource returned HTTP 500 fault with the expected message"
}
finally {
    Remove-Item $requestFile, $responseFile -Force -ErrorAction SilentlyContinue
}


# ========================================
# TEST 12: WEBSOCKET NOTIFICATION
# ========================================

Write-Host "`nTEST 12: WebSocket notification" -ForegroundColor Cyan

$socket = New-Object System.Net.WebSockets.ClientWebSocket
$notificationCts = $null

try {
    $wsBaseUrl = $BaseUrl

    if ($wsBaseUrl.StartsWith("https://")) {
        $wsBaseUrl = $wsBaseUrl.Replace("https://", "wss://")
    }
    elseif ($wsBaseUrl.StartsWith("http://")) {
        $wsBaseUrl = $wsBaseUrl.Replace("http://", "ws://")
    }

    $wsUri = "$wsBaseUrl/ws?access_token=$([uri]::EscapeDataString($login.token))"

    $socket.ConnectAsync(
        [Uri]$wsUri,
        [Threading.CancellationToken]::None
    ).GetAwaiter().GetResult() | Out-Null

    $subscribeMessage = @{
        action = "subscribe"
        resourceId = "4247-R1"
    } | ConvertTo-Json -Compress

    $subscribeBytes = [System.Text.Encoding]::UTF8.GetBytes($subscribeMessage)
    $subscribeSegment = [System.ArraySegment[byte]]::new($subscribeBytes)

    $socket.SendAsync(
        $subscribeSegment,
        [System.Net.WebSockets.WebSocketMessageType]::Text,
        $true,
        [Threading.CancellationToken]::None
    ).GetAwaiter().GetResult() | Out-Null

    $ackCts = New-Object System.Threading.CancellationTokenSource
    $ackCts.CancelAfter(10000)

    try {
        $ackText = Receive-WebSocketMessage `
            -Socket $socket `
            -CancellationToken $ackCts.Token
    }
    finally {
        $ackCts.Dispose()
    }

    $ack = $ackText | ConvertFrom-Json

    if ($ack.type -ne "subscribed") {
        throw "WebSocket subscription was not acknowledged. Response: $ackText"
    }

    $wsTransactionId = New-TestId "WS"

    $wsTransactionBody = @{
        transactionId = $wsTransactionId
        resourceId = "4247-R1"
        quantity = 3
    } | ConvertTo-Json

    Invoke-RestMethod `
        -Uri "$BaseUrl/api/transactions" `
        -Method Post `
        -Headers $headers `
        -ContentType "application/json" `
        -Body $wsTransactionBody | Out-Null

    $notificationCts = New-Object System.Threading.CancellationTokenSource
    $notificationCts.CancelAfter(10000)

    $notificationText = Receive-WebSocketMessage `
        -Socket $socket `
        -CancellationToken $notificationCts.Token

    $notification = $notificationText | ConvertFrom-Json

    if ($notification.eventType -ne "created") {
        throw "Expected WebSocket created notification. Received: $notificationText"
    }

    if ($notification.transactionId -ne $wsTransactionId) {
        throw "WebSocket notification transaction ID does not match. Received: $notificationText"
    }

    Write-Pass "WebSocket received created notification"
}
catch {
    if ($_.Exception -is [System.OperationCanceledException]) {
        throw "WebSocket timed out waiting for subscription acknowledgement or notification"
    }

    throw
}
finally {
    if ($null -ne $notificationCts) {
        $notificationCts.Dispose()
    }

    if ($socket.State -eq [System.Net.WebSockets.WebSocketState]::Open) {
        try {
            $socket.CloseAsync(
                [System.Net.WebSockets.WebSocketCloseStatus]::NormalClosure,
                "Test completed",
                [Threading.CancellationToken]::None
            ).GetAwaiter().GetResult() | Out-Null
        }
        catch {
            Write-Host "WebSocket close warning: $($_.Exception.Message)" -ForegroundColor Yellow
        }
    }

    $socket.Dispose()
}


# ========================================
# TEST 13: CREATE RESERVATION BEFORE RESET
# ========================================

Write-Host "`nTEST 13: Create inventory reservation before Reset" -ForegroundColor Cyan

$resetTransactionId = New-TestId "RESET"

$reservationBody = @{
    transactionId = $resetTransactionId
    resourceId = "4247-R1"
    quantity = 5
} | ConvertTo-Json

$reservation = Invoke-RestMethod `
    -Uri "$BaseUrl/api/inventory/reserve" `
    -Method Post `
    -Headers $headers `
    -ContentType "application/json" `
    -Body $reservationBody

if (-not $reservation.success) {
    throw "Inventory reservation test failed"
}

Write-Pass "Admin inventory reservation created"


# ========================================
# TEST 14: RESET INVENTORY
# ========================================

Write-Host "`nTEST 14: Reset inventory" -ForegroundColor Cyan

$reset = Invoke-RestMethod `
    -Uri "$BaseUrl/api/inventory/reset" `
    -Method Post `
    -Headers $headers

if (-not $reset.success) {
    throw "Inventory reset failed"
}

Write-Pass "Inventory reset successful"


# ========================================
# TEST 15: VERIFY CAPACITIES
# ========================================

Write-Host "`nTEST 15: Verify original capacities" -ForegroundColor Cyan

$expectedCapacities = @{
    "4247-R1" = 4267
    "4247-R2" = 4272
    "4247-R3" = 4277
}

foreach ($resourceId in $expectedCapacities.Keys) {
    $availability = Get-Availability -ResourceId $resourceId -Headers $headers

    if ($availability.remaining -ne $expectedCapacities[$resourceId]) {
        throw "Reset capacity verification failed for $resourceId"
    }
}

Write-Pass "All inventory capacities restored"


# ========================================
# TEST 16: OLD RESERVATION AFTER RESET
# ========================================

Write-Host "`nTEST 16: Verify old reservation was deactivated" -ForegroundColor Cyan

Test-ExpectedStatus `
    -Uri "$BaseUrl/api/inventory/release/$resetTransactionId" `
    -Method Delete `
    -Headers $headers `
    -ExpectedStatus 400 | Out-Null

Write-Pass "Old reservation cannot be released after Reset"


# ========================================
# TEST 17: OPTIONAL GRPC DOWN TEST
# ========================================

if ($env:SCM_TEST_GRPC_DOWN -eq "1") {

    Write-Host "`nTEST 17: Simulate unavailable gRPC ServiceB" -ForegroundColor Cyan

    $namespace = "scm-4247"
    $deployment = "serviceb"
    $originalReplicas = 1
    $scaleDownCompleted = $false

    try {
        $replicaOutput = kubectl get deployment $deployment `
            -n $namespace `
            -o "jsonpath={.spec.replicas}"

        if ($LASTEXITCODE -ne 0) {
            throw "Unable to read ServiceB deployment replicas"
        }

        if (-not [string]::IsNullOrWhiteSpace($replicaOutput)) {
            $originalReplicas = [int]$replicaOutput
        }

        if ($originalReplicas -lt 1) {
            throw "ServiceB must have at least one replica before this test"
        }

        $podOutput = kubectl get pods `
            -n $namespace `
            -l app=serviceb `
            -o name

        if ($LASTEXITCODE -ne 0 -or
            [string]::IsNullOrWhiteSpace(($podOutput -join ""))) {
            throw "Could not find ServiceB pods using label app=serviceb. Check the deployment selector before running this test."
        }

        kubectl scale deployment/$deployment `
            -n $namespace `
            --replicas=0

        if ($LASTEXITCODE -ne 0) {
            throw "Unable to scale ServiceB down"
        }

        $scaleDownCompleted = $true

        kubectl wait `
            --for=delete `
            pod `
            -l app=serviceb `
            -n $namespace `
            --timeout=90s

        if ($LASTEXITCODE -ne 0) {
            throw "ServiceB pods did not terminate"
        }

        Test-ExpectedStatus `
            -Uri "$BaseUrl/api/inventory/4247-R1" `
            -Method Get `
            -Headers $headers `
            -ExpectedStatus 503 | Out-Null

        Write-Pass "ServiceA returned HTTP 503 when gRPC ServiceB was unavailable"
    }
    finally {
        if ($scaleDownCompleted) {
            Write-Host "Restoring ServiceB..." -ForegroundColor Yellow

            kubectl scale deployment/$deployment `
                -n $namespace `
                "--replicas=$originalReplicas"

            if ($LASTEXITCODE -ne 0) {
                throw "Unable to restore ServiceB replicas"
            }

            kubectl rollout status deployment/$deployment `
                -n $namespace `
                --timeout=120s

            if ($LASTEXITCODE -ne 0) {
                throw "ServiceB did not recover successfully"
            }

            Write-Host "ServiceB restored." -ForegroundColor Green
        }
    }
}
else {
    Write-Host "`nTEST 17: Skipped (set SCM_TEST_GRPC_DOWN=1 to enable)" -ForegroundColor Yellow
}


# ========================================
# FINAL RESULT
# ========================================

Write-Host "`n========================================" -ForegroundColor Green
Write-Host "ALL $TestCount INTEGRATION TESTS PASSED" -ForegroundColor Green
Write-Host "========================================" -ForegroundColor Green
