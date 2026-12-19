\# SCM-4247 — Retail Microservices System



\## 1. Project Information



| Setting | Value |

|---|---|

| Assignment Number | 4247 |

| Project | Retail |

| Service A | Order / Transaction Service |

| Service B | Inventory Service |

| Kubernetes Namespace | `scm-4247` |

| Target Framework | `.NET 11` |



\## 2. Project Overview



This project implements a retail microservices system consisting of two independent services.



\- \*\*Service A:\*\* Manages transactions and exposes REST, SOAP, and WebSocket interfaces.

\- \*\*Service B:\*\* Manages inventory availability and reservation operations through gRPC.



Service A communicates with Service B using a strongly typed gRPC client.



\## 3. System Architecture



| Component | Responsibility | Communication |

|---|---|---|

| Service A | Transaction management | REST |

| Service A | Inventory availability | SOAP |

| Service A | Real-time notifications | WebSocket |

| Service B | Inventory management | gRPC |

| Authentication | Authentication and authorization | JWT |

| Deployment | Containerization and orchestration | Docker / Kubernetes |



\## 4. Assignment Configuration



| Setting | Value |

|---|---|

| Assignment Number | 4247 |

| Project Name | Retail |

| Namespace | `scm-4247` |

| Resource 1 | `4247-R1` |

| Resource 1 Capacity | 4267 |

| Resource 2 | `4247-R2` |

| Resource 2 Capacity | 4272 |

| Resource 3 | `4247-R3` |

| Resource 3 Capacity | 4277 |



\### Business Rule



Resource 1 must retain at least \*\*2 units\*\* after a reservation.



The inventory service validates reservation operations to prevent violating this rule.



\## 5. Authentication and Authorization



The system uses JWT Bearer authentication.



\### Demo Accounts



| Username | Password | Role |

|---|---|---|

| admin | admin123 | Admin |

| user | user123 | User |



\### Authorization Rules



\- Protected REST endpoints require a valid JWT.

\- Inventory reservation, adjustment, release, and reset operations require the Admin role.

\- Transaction update and delete operations require the Admin role.

\- WebSocket connections require a valid JWT.

\- Unauthorized requests return HTTP 401.

\- Authenticated users without the required role receive HTTP 403.



\*\*Security Note:\*\* Demo credentials are intended for assignment testing only. JWT signing keys must be provided through runtime environment variables or Kubernetes Secrets. Never commit `.env` or real secrets to source control.



\## 6. Service Interfaces



\### 6.1 REST API



Service A exposes REST endpoints for authentication, transactions, and inventory operations.



| Method | Endpoint | Description |

|---|---|---|

| POST | `/api/auth/login` | Authenticate and obtain a JWT |

| POST | `/api/transactions` | Create a transaction |

| GET | `/api/transactions` | Retrieve transactions |

| GET | `/api/transactions/{transactionId}` | Retrieve a transaction |

| PUT | `/api/transactions/{transactionId}` | Update a transaction |

| DELETE | `/api/transactions/{transactionId}` | Delete a transaction |

| GET | `/api/inventory/{resourceId}` | Get inventory availability |

| POST | `/api/inventory/reserve` | Reserve inventory (Admin only) |

| PUT | `/api/inventory/adjust` | Adjust a reservation |

| DELETE | `/api/inventory/release/{transactionId}` | Release a reservation |

| POST | `/api/inventory/reset` | Reset inventory (Admin only) |



Protected requests use the following header:



`Authorization: Bearer <JWT\_TOKEN>`



\### OpenAPI



The OpenAPI specification is available at:



`/openapi/v1.json`



A generated specification is also included in:



`ServiceA/openapi.json`



\### 6.2 SOAP API



The availability SOAP service is hosted at:



`/AvailabilityService.asmx`



WSDL:



`/AvailabilityService.asmx?wsdl`



The SOAP service retrieves inventory availability through the gRPC service and returns XML responses or SOAP Faults for invalid requests.



Example SOAP files are provided in the `ServiceA` directory:



\- `soap-request.xml`

\- `soap-response.xml`

\- `soap-fault.xml`

\- `AvailabilityService.wsdl`



\### 6.3 WebSocket API



WebSocket endpoint:



`/ws`



Clients authenticate using the `access\_token` query parameter.



Example subscription message:



```json

{

&#x20; "action": "subscribe",

&#x20; "resourceId": "4247-R1"

}

```



The server validates the requested resource before accepting a subscription.



Valid subscriptions receive an acknowledgement, while unknown resources receive an error response.



REST transaction events are sent to subscribed clients as real-time notifications.



A persistent console client is available in the `WebSocketClient` project.



\### 6.4 gRPC API



Service B exposes typed gRPC operations for inventory management:



\- Get availability

\- Reserve inventory

\- Adjust reservations

\- Release reservations



Protocol Buffer definition:



`ServiceB/Protos/inventory.proto`



Service A uses a strongly typed gRPC client to communicate with Service B.



\## 7. Running the Project



\### 7.1 Prerequisites



\- .NET SDK 11

\- Docker Desktop

\- Docker Compose

\- Kubernetes enabled in Docker Desktop

\- kubectl

\- PowerShell



\### 7.2 Run with Docker Compose



Create a local `.env` file using `.env.example` as a template and provide a secure JWT signing key.



Build the Docker images:



```powershell

docker compose build

```



Start the services:



```powershell

docker compose up -d

```



Check running containers:



```powershell

docker compose ps

```



Stop the containers:



```powershell

docker compose down

```



\### 7.3 Kubernetes Deployment



The Kubernetes manifests are located in the `k8s` directory.



The deployment includes:



\- Namespace: `scm-4247`

\- Service A Deployment and Service

\- Service B Deployment and Service

\- Kubernetes Secret: `scm-4247-jwt`

\- Container image configurations



The `build-and-deploy.ps1` script automatically:



1\. Builds the .NET solution.

2\. Runs the .NET test command.

3\. Creates the Kubernetes namespace.

4\. Reads the `JWT\_KEY` value from the local `.env` file.

5\. Creates or updates the Kubernetes JWT Secret.

6\. Builds the Docker images.

7\. Updates the Kubernetes image versions.

8\. Applies the Kubernetes manifests.

9\. Restarts the deployments.

10\. Waits for successful rollouts and displays deployment status.



\*\*Important:\*\* Make sure the local `.env` file exists and contains a valid `JWT\_KEY` before running the deployment script. The script creates or updates the Kubernetes Secret automatically. Never commit `.env`.



Run the deployment script:



```powershell

powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\\build-and-deploy.ps1

```



Check deployment status:



```powershell

kubectl get deployments -n scm-4247

kubectl get pods -n scm-4247

kubectl get services -n scm-4247

```



Example port forwarding:



```powershell

kubectl port-forward -n scm-4247 service/servicea 5099:8080

```



\## 8. Testing



The repository includes:



\- `integration-test.ps1`: Automated integration tests.

\- `integration-test-results.txt`: Saved integration test output.

\- `WebSocketClient`: Persistent WebSocket console client.



\### 8.1 Automated Integration Tests



The integration test script covers the following eight scenarios:



| Test | Expected Result |

|---|---|

| Admin login | JWT returned |

| Request without JWT | HTTP 401 |

| Normal user attempts inventory reservation | HTTP 403 |

| Create transaction through REST and gRPC | Transaction created |

| Admin inventory reservation | Reservation created |

| Inventory reset | Inventory restored |

| Verify original capacities | Original capacities restored |

| Release old reservation after reset | Request rejected |



\*\*Latest Test Result:\*\* All 8 integration tests passed successfully.



\### 8.2 Additional Verified Scenarios



The following scenarios were also tested during development:



\- User attempts an Admin-only operation and receives HTTP 403.

\- Invalid WebSocket resource subscription is rejected.

\- Valid WebSocket resource subscription is acknowledged.

\- REST transaction creation produces a WebSocket notification.

\- Invalid SOAP resource produces a SOAP Fault.

\- Duplicate transaction and reservation operations are rejected.

\- The minimum inventory rule is enforced.



\### 8.3 Run Integration Tests



Run the integration test script:



```powershell

powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\\integration-test.ps1

```



To save the test output:



```powershell

powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\\integration-test.ps1 2>\&1 | Tee-Object -FilePath .\\integration-test-results.txt

```



Both Service A and Service B must be running before executing the integration tests.



\## 9. Repository Structure



```text

SCM-4247/

|

|-- ServiceA/

|   |-- Controllers/

|   |-- Data/

|   |-- Services/

|   |-- Dockerfile

|   |-- AvailabilityService.wsdl

|   |-- openapi.json

|   |-- soap-request.xml

|   |-- soap-response.xml

|   |-- soap-fault.xml

|

|-- ServiceB/

|   |-- Protos/

|   |-- Services/

|   |-- Dockerfile

|

|-- WebSocketClient/

|-- k8s/

|-- docker-compose.yml

|-- build-and-deploy.ps1

|-- integration-test.ps1

|-- integration-test-results.txt

|-- deployment-results.txt

|-- assignment-config.json

|-- .env.example

|-- .gitignore

|-- README.md

```



\## 10. Main Package Versions



The following are the main explicitly configured package versions:



| Package | Version |

|---|---|

| Microsoft.AspNetCore.OpenApi | 11.0.1 |

| Microsoft.AspNetCore.Authentication.JwtBearer | 11.0.1 |

| Microsoft.Bcl.Cryptography | 11.0.1 |

| Grpc.AspNetCore | 2.76.0 |

| Google.Protobuf | 3.33.2 |

| Grpc.Tools | 2.76.0 |

| SoapCore | 1.2.1.18 |



The project targets .NET 11.



\## 11. Sources of External Code and Documentation



The project uses official frameworks, libraries, and documentation:



\- \[.NET Documentation](https://learn.microsoft.com/en-us/dotnet/)

\- \[ASP.NET Core Documentation](https://learn.microsoft.com/en-us/aspnet/core/)

\- \[gRPC for .NET](https://learn.microsoft.com/en-us/aspnet/core/grpc/)

\- \[Protocol Buffers Documentation](https://protobuf.dev/)

\- \[Docker Documentation](https://docs.docker.com/)

\- \[Kubernetes Documentation](https://kubernetes.io/docs/)

\- \[JWT Documentation](https://jwt.io/introduction)



Third-party dependencies are referenced through NuGet packages.



\## 12. Version Control



The source code is maintained using Git and hosted on GitHub.



Repository:



https://github.com/ahmedmohamed1968/SCM-4247



The repository contains the application source code, configuration files, Protocol Buffer definitions, deployment manifests, automation scripts, and documentation.
