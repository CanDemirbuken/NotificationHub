# NotificationHub

NotificationHub is a message-driven notification system built with .NET 10, RabbitMQ, SQL Server, and Entity Framework Core.

The project demonstrates asynchronous notification processing, message-oriented architecture, concurrent message consumption, delayed retry mechanisms, dead letter handling, and messaging reliability patterns using the native RabbitMQ .NET client.

NotificationHub supports three notification types:

- Email
- SMS
- Push Notification

The project is designed as a hands-on learning and portfolio project focused on RabbitMQ and backend software architecture. Notification delivery is simulated without integrating external providers.

## Technology Stack

- .NET 10 LTS
- C#
- ASP.NET Core Web API
- .NET Worker Service
- RabbitMQ
- RabbitMQ.Client
- Microsoft SQL Server
- Entity Framework Core (Code First)
- Swagger / OpenAPI
- Dependency Injection
- Microsoft.Extensions.Logging

## Solution Structure

```text
NotificationHub
├── NotificationHub.API
├── NotificationHub.Core
├── NotificationHub.Infrastructure
└── NotificationHub.Worker
```

| Project | Responsibility |
|---|---|
| NotificationHub.API | REST API and notification management endpoints |
| NotificationHub.Core | Domain entities, enums, interfaces, DTOs, exceptions, policies, and message contracts |
| NotificationHub.Infrastructure | Database persistence, RabbitMQ infrastructure, notification senders, and service implementations |
| NotificationHub.Worker | Consumer orchestration, background message consumption, and worker lifecycle management |

## Architecture

The application follows a layered architecture with clear separation of responsibilities.

```mermaid
flowchart TD
    Client[Client / Swagger] --> API[NotificationHub.API]
    API --> Service[Notification Service]
    Service --> DB[(SQL Server)]
    Service --> Publisher[RabbitMQ Notification Publisher]

    Publisher --> Exchange[Main Direct Exchange]

    Exchange -->|email| EQ[Email Queue]
    Exchange -->|sms| SQ[SMS Queue]
    Exchange -->|push| PQ[Push Queue]

    EQ --> EC[Email Consumer]
    SQ --> SC[SMS Consumer]
    PQ --> PC[Push Consumer]

    Worker[NotificationHub.Worker] -.->|Manages| EC
    Worker -.->|Manages| SC
    Worker -.->|Manages| PC

    EC --> Processing[Notification Processing Service]
    SC --> Processing
    PC --> Processing

    Processing --> DB

    Processing --> ES[Email Sender]
    Processing --> SS[SMS Sender]
    Processing --> PS[Push Sender]

    Processing --> Result[Processing Outcome]

    Result -->|Retry Required| RP[Retry Publisher]
    RP --> RE[Retry Exchange]
    RE --> RQ[Delayed Retry Queues]
    RQ -->|TTL Expired| Exchange

    Result -->|Failed| NACK[NACK without Requeue]
    NACK --> DLE[Dead Letter Exchange]
    DLE --> DLQ[Dead Letter Queues]

    Result -->|Succeeded or Already Processed| ACK[ACK Message]
```

The API accepts notification requests, persists notification records, and publishes messages to RabbitMQ.

The Worker consumes messages asynchronously, executes the appropriate notification sender, records processing attempts, and determines the appropriate message acknowledgement strategy.

Transient delivery failures are handled through delayed retries, while permanent failures and exhausted retries are routed to dedicated dead letter queues.

Failed notifications can also be manually retried through the REST API without losing historical processing attempts.

## RabbitMQ Topology

NotificationHub uses three durable direct exchanges and fifteen durable queues.

### Exchanges

| Exchange | Type | Responsibility |
|---|---|---|
| notification.exchange | Direct | Routes notifications to main processing queues |
| notification.retry.exchange | Direct | Routes notifications to delayed retry queues |
| notification.deadletter.exchange | Direct | Routes rejected notifications to dead letter queues |

### Main Queues

| Notification Type | Routing Key | Queue |
|---|---|---|
| Email | email | email.queue |
| SMS | sms | sms.queue |
| Push | push | push.queue |

Each main queue is configured with a dead letter exchange and a corresponding dead letter routing key.

### Retry Queues

| Notification Type | Routing Key | Queue | TTL |
|---|---|---|---:|
| Email | email.retry.10s | email.retry.10s.queue | 10 seconds |
| Email | email.retry.30s | email.retry.30s.queue | 30 seconds |
| Email | email.retry.60s | email.retry.60s.queue | 60 seconds |
| SMS | sms.retry.10s | sms.retry.10s.queue | 10 seconds |
| SMS | sms.retry.30s | sms.retry.30s.queue | 30 seconds |
| SMS | sms.retry.60s | sms.retry.60s.queue | 60 seconds |
| Push | push.retry.10s | push.retry.10s.queue | 10 seconds |
| Push | push.retry.30s | push.retry.30s.queue | 30 seconds |
| Push | push.retry.60s | push.retry.60s.queue | 60 seconds |

Retry queues use queue-level message TTL and dead letter routing to return expired messages to their original processing queues.

No application-level timer, retry queue consumer, or external RabbitMQ plugin is required.

### Dead Letter Queues

| Notification Type | Routing Key | Queue |
|---|---|---|
| Email | email | email.deadletter.queue |
| SMS | sms | sms.deadletter.queue |
| Push | push | push.deadletter.queue |

Dead letter queues are passive queues used for failure isolation, operational inspection, and troubleshooting.

### Topology Overview

```mermaid
flowchart LR
    Publisher[Notification Publisher] --> Main[notification.exchange]

    Main -->|email| EQ[email.queue]
    Main -->|sms| SQ[sms.queue]
    Main -->|push| PQ[push.queue]

    RetryPublisher[Retry Publisher] --> Retry[notification.retry.exchange]

    Retry --> ERQ[Email Retry Queues]
    Retry --> SRQ[SMS Retry Queues]
    Retry --> PRQ[Push Retry Queues]

    ERQ -->|TTL Expired| Main
    SRQ -->|TTL Expired| Main
    PRQ -->|TTL Expired| Main

    EQ -->|Rejected| DLX[notification.deadletter.exchange]
    SQ -->|Rejected| DLX
    PQ -->|Rejected| DLX

    DLX --> EDQ[email.deadletter.queue]
    DLX --> SDQ[sms.deadletter.queue]
    DLX --> PDQ[push.deadletter.queue]
```

### Messaging Features

- Durable exchanges and queues
- Persistent messages
- JSON message serialization and deserialization
- Full payload message contracts
- Shared topology initialization
- Centralized connection management
- Thread-safe connection initialization
- Automatic connection recovery
- Independent publishing channels
- Asynchronous message publishing
- Asynchronous event-driven message consumption
- Independent consumer channels
- Manual message acknowledgements
- Negative acknowledgements and message requeueing
- Prefetch configuration
- Concurrent notification processing
- Message validation and exception classification
- Delayed retries using TTL and dead letter exchanges
- Explicit retry limits through an application-level retry policy
- Dedicated dead letter queues
- Manual notification retry
- Retry cycle tracking
- Cycle-aware duplicate processing protection
- Cooperative cancellation and graceful shutdown

## Consumer Architecture

NotificationHub uses a single Worker Service to manage three independent RabbitMQ consumer instances.

Each consumer has a dedicated channel while sharing a single RabbitMQ connection within the Worker process.

```mermaid
flowchart TD
    Worker[NotificationWorker]
    CM[RabbitMQ Connection Manager]
    Connection[Shared RabbitMQ Connection]

    Worker --> CM
    CM --> Connection

    Connection --> C1[Email Channel]
    Connection --> C2[SMS Channel]
    Connection --> C3[Push Channel]

    C1 --> EC[Email Consumer]
    C2 --> SC[SMS Consumer]
    C3 --> PC[Push Consumer]

    EC --> EQ[email.queue]
    SC --> SQ[sms.queue]
    PC --> PQ[push.queue]
```

| Configuration | Value |
|---|---|
| Worker Services | 1 |
| RabbitMQ Connections per Worker | 1 |
| Consumer Instances | 3 |
| Consumer Channels | 3 |
| Prefetch Count per Consumer | 1 |
| Automatic Acknowledgement | Disabled |
| Graceful Shutdown Budget | 30 seconds |
| Host Shutdown Timeout | 45 seconds |

Each consumer processes messages sequentially within its own channel, while Email, SMS, and Push consumers operate independently and concurrently.

### Consumer Responsibilities

- Channel creation and lifecycle management
- Queue subscription
- Message deserialization and validation
- Per-message dependency injection scope creation
- Notification processing service resolution
- Processing outcome evaluation
- Delayed retry publishing
- Retry cycle preservation
- Manual ACK/NACK management
- Exception and cancellation handling
- Resource cleanup

## Message Processing

The notification processing service manages the notification lifecycle and delegates delivery to the appropriate sender implementation.

Processing decisions are communicated to the consumer through a dedicated processing result contract.

### Processing Outcomes

| Outcome | Description |
|---|---|
| Succeeded | Notification delivery completed successfully |
| RetryRequired | A transient failure occurred and additional retries are available |
| Failed | A permanent failure occurred or the retry limit was reached |
| AlreadyProcessed | The message or processing attempt no longer requires execution |

### Processing Flow

```mermaid
flowchart TD
    A[Receive Message] --> B[Deserialize and Validate Message]

    B -->|Invalid| DLQ[Reject without Requeue]
    B -->|Valid| C[Create DI Scope]

    C --> D[Load Notification]
    D --> E{Notification Exists and Type Matches?}

    E -->|No| DLQ
    E -->|Yes| F{Compare Retry Cycles}

    F -->|Older Cycle| ACK[ACK Message]
    F -->|Future Cycle| DLQ
    F -->|Current Cycle| G{Attempt State}

    G -->|Already Succeeded or Superseded| ACK
    G -->|Previously Failed| R[Restore Processing Outcome]
    G -->|New or Incomplete| H[Create or Reuse Attempt]

    H --> I[Set Status to Processing]
    I --> J[Persist Processing State]
    J --> K[Execute Notification Sender]

    K -->|Success| L[Set Status to Succeeded]
    K -->|Transient Failure| M{Retries Available?}
    K -->|Permanent or Unexpected Sender Failure| N[Set Status to Failed]

    M -->|Yes| O[Set Status to Retrying]
    M -->|No| N

    L --> P[Persist Attempt Result]
    O --> P
    N --> P

    P --> Q{Processing Outcome}
    R --> Q

    Q -->|Succeeded or Already Processed| ACK
    Q -->|Retry Required| RP[Publish Delayed Retry]
    Q -->|Failed| DLQ

    RP -->|Publish Operation Completed| ACK
    RP -->|Publish Error| REQUEUE[NACK with Requeue]
    D -->|Infrastructure Failure| REQUEUE
    G -->|Infrastructure Failure| REQUEUE
    J -->|Infrastructure Failure| REQUEUE
    P -->|Infrastructure Failure| REQUEUE

    DLQ --> DEAD[Dead Letter Queue]
```

Infrastructure failures during processing are handled separately from notification delivery failures. Cancellation leaves the message unacknowledged, allowing RabbitMQ to redeliver it when the channel closes.

### Notification Senders

All notification senders implement a common `INotificationSender` interface.

| Sender | Delivery Type | Default Simulated Duration |
|---|---|---:|
| EmailSender | Email | 1000 ms |
| SmsSender | SMS | 500 ms |
| PushSender | Push | 250 ms |

Sender implementations are independent of RabbitMQ and database persistence.

### Development-Only Failure Simulation

All three senders support controlled delivery failures in the Development environment. The sender checks `IHostEnvironment.IsDevelopment()` after its simulated delivery delay and before reporting success. `Microsoft.Extensions.Hosting.Abstractions` provides the environment abstraction.

Outside Development, recipient-based failure injection is disabled. Delivery remains simulated; no external notification provider is called in any environment.

The following recipient values are documented for the implemented Email scenarios and the verified SMS and Push scenarios:

| Scenario | Email recipient | SMS recipient | Push recipient |
|---|---|---|---|
| Successful delivery | `success@example.com` | — | — |
| Transient failure once | `retry-once@example.com` | `+905550000001` | — |
| Transient failure twice | `retry-twice@example.com` | — | `retry-twice` |
| Persistent transient failure | `transient@example.com` | `+905550000003` | `transient` |
| Permanent failure | `permanent@example.com` | — | `permanent` |
| Unexpected sender failure | `unexpected@example.com` | — | — |
| Manual retry recovery | `manual-retry@example.com` | — | — |

A dash indicates a recipient mapping not documented here, not an unsupported scenario. The sender implementations are the source of truth for all simulation mappings.

Retry-once and retry-twice scenarios use `RetryCount` to determine when delivery succeeds. The persistent transient scenario exhausts the automatic retry policy. The Email manual retry scenario fails permanently in cycle zero and succeeds in subsequent cycles.

### Exception Classification

| Exception | Responsibility | Behaviour |
|---|---|---|
| TransientNotificationException | Temporary notification delivery failure | Retry when retry capacity is available |
| PermanentNotificationException | Non-recoverable notification delivery failure | Mark as Failed and route to DLQ |
| InvalidNotificationMessageException | Invalid or inconsistent message | Route to DLQ |
| NotificationRetryConflictException | Invalid manual retry operation | Return HTTP 409 Conflict |
| OperationCanceledException | Cooperative cancellation | Leave the message unacknowledged when processing is cancelled |

Unexpected exceptions originating from notification senders are treated as terminal delivery failures.

Unexpected infrastructure exceptions escaping the processing service are handled by the consumer through negative acknowledgement with requeue.

## Automatic Retry Mechanism

NotificationHub implements delayed retries using native RabbitMQ queue TTL and dead letter routing.

The retry policy allows a maximum of three automatic retries after the initial processing attempt.

| Attempt | RetryCount | Retry Delay |
|---|---:|---:|
| Initial Attempt | 0 | Immediate |
| First Retry | 1 | 10 seconds |
| Second Retry | 2 | 30 seconds |
| Third Retry | 3 | 60 seconds |

Each retry cycle supports a maximum of four distinct attempt records. Infrastructure failures and message redelivery may cause the sender to execute more than once for the same attempt.

The configured cumulative retry delay is 100 seconds, excluding processing time, queue waiting time, and broker scheduling overhead.

### Retry Flow

```mermaid
flowchart TD
    A[Initial Attempt - RetryCount 0] --> B{Result}

    B -->|Success| S[Succeeded]
    B -->|Permanent Failure| F[Failed / DLQ]
    B -->|Transient Failure| R1[10 Second Retry Queue]

    R1 --> A1[RetryCount 1]
    A1 --> B1{Result}

    B1 -->|Success| S
    B1 -->|Permanent Failure| F
    B1 -->|Transient Failure| R2[30 Second Retry Queue]

    R2 --> A2[RetryCount 2]
    A2 --> B2{Result}

    B2 -->|Success| S
    B2 -->|Permanent Failure| F
    B2 -->|Transient Failure| R3[60 Second Retry Queue]

    R3 --> A3[RetryCount 3]
    A3 --> B3{Result}

    B3 -->|Success| S
    B3 -->|Failure| F
```

When a transient delivery failure occurs:

1. The failed attempt is persisted in SQL Server.
2. The notification status is updated to Retrying.
3. The consumer creates a new message with an incremented RetryCount.
4. The current RetryCycle is preserved.
5. The retry publisher routes the message to the appropriate retry queue.
6. The original message is acknowledged after the retry publish operation completes.
7. RabbitMQ returns the retry message to its main queue after the configured TTL expires.

Publisher confirms are not yet implemented. Completion of the publish operation does not currently guarantee broker acceptance.

### Publisher Responsibilities

| Publisher | Responsibility |
|---|---|
| RabbitMqNotificationPublisher | Initial notification publishing and manual retry publishing |
| RabbitMqNotificationRetryPublisher | Delayed automatic retry publishing |

Publishers are responsible for serialization, routing, channel management, and publishing.

Retry policy decisions and retry counter management remain outside the publisher implementations.

## Dead Letter Handling

Messages are routed to dedicated dead letter queues through RabbitMQ's native dead letter mechanism.

### Dead Letter Scenarios

- Permanent notification delivery failure
- Exhausted automatic retries
- Unexpected notification sender failure
- Invalid JSON payload
- Invalid notification message
- Missing notification record
- Notification type mismatch
- Invalid retry count
- Negative retry cycle
- Message retry cycle greater than the current notification retry cycle

For valid notifications that reach a terminal delivery failure, the notification status is updated to Failed and the corresponding attempt result is persisted before the message is rejected.

Invalid messages may be routed to a dead letter queue without creating or updating a notification attempt.

### Operational Inspection

Dead letter messages can be inspected through RabbitMQ Management.

RabbitMQ's `x-death` headers provide dead letter history, including:

- Source queue
- Dead letter reason
- Dead letter count
- Exchange
- Routing keys
- Dead letter timestamps

Application-level delivery errors are stored in `NotificationAttempts.ErrorMessage`.

### Dead Letter Recovery

Dead letter queues do not have dedicated consumers or automatic retry mechanisms.

Failed notifications can be recovered through the manual retry API.

Manual retry creates a new message using the notification data stored in SQL Server rather than replaying the original dead letter message.

Existing dead letter messages are not automatically removed when a manual retry is initiated.

## Manual Retry Mechanism

Manual retry allows failed notifications to enter a new processing cycle while preserving all previous processing attempts.

Only notifications in the Failed status are eligible for manual retry.

### Retry Cycle Management

NotificationHub distinguishes between automatic retry attempts and manual retry cycles.

| Property | Responsibility |
|---|---|
| Notifications.CurrentRetryCycle | Current processing cycle of a notification |
| NotificationAttempts.RetryCycle | Historical processing cycle associated with an attempt |
| NotificationAttempts.RetryCount | Attempt number within a processing cycle |
| NotificationMessage.RetryCycle | Processing cycle associated with a message |
| NotificationMessage.RetryCount | Attempt number associated with a message |

The initial processing cycle starts at zero.

Automatic retries increment RetryCount while preserving RetryCycle.

Manual retries increment the notification's CurrentRetryCycle and publish a new message with RetryCount set to zero.

### Example Attempt History

| NotificationId | RetryCycle | RetryCount | IsSuccessful |
|---|---:|---:|---|
| ABC | 0 | 0 | False |
| ABC | 0 | 1 | False |
| ABC | 0 | 2 | False |
| ABC | 0 | 3 | False |
| ABC | 1 | 0 | False |
| ABC | 1 | 1 | True |

In this example, the initial processing cycle exhausted all automatic retries.

A manual retry initiated a new cycle, and the notification succeeded during the first automatic retry of that cycle.

All previous attempts remain available for historical inspection.

### Manual Retry Flow

```mermaid
flowchart TD
    A[POST Manual Retry] --> B[Load Notification]
    B --> C{Notification Exists?}

    C -->|No| NF[404 Not Found]
    C -->|Yes| D{Status is Failed?}

    D -->|No| CF[409 Conflict]
    D -->|Yes| E[Atomic Conditional Update: Increment CurrentRetryCycle and Set Pending]

    E --> F{Affected Rows}

    F -->|0| CF
    F -->|1| H[Create Message with New RetryCycle]
    H --> I[Set RetryCount to 0]
    I --> J[Publish to Main Exchange]

    J -->|Publish Error| ERR[Application Error / Pending State May Remain]
    J -->|Publish Operation Completed| K[Conditional Pending to Queued Update]

    K --> L[Read Current Notification State]
    L --> M[202 Accepted]
```

### Concurrent Manual Retry Protection

Manual retry uses an atomic conditional SQL Server update through Entity Framework Core's `ExecuteUpdateAsync`.

The update requires:

- Matching notification ID
- Failed notification status
- Matching current retry cycle

Only one concurrent request can successfully transition the same failed notification cycle to a new pending cycle.

Requests operating on an outdated notification state receive HTTP 409 Conflict.

This mechanism does not require an application-level lock or distributed locking infrastructure.

### Cycle-Aware Message Processing

| Incoming Message Cycle | Behaviour |
|---|---|
| Older than CurrentRetryCycle | Skip processing and acknowledge |
| Equal to CurrentRetryCycle | Continue with normal processing and attempt validation |
| Greater than CurrentRetryCycle | Reject as an invalid message and route to DLQ |

Cycle-aware processing prevents messages from previous manual retry cycles from being intentionally processed as part of the current cycle.

The current implementation does not provide an atomic processing claim across multiple concurrent Worker instances.

## Message Acknowledgement Strategy

| Scenario | Consumer Behaviour |
|---|---|
| Successful notification processing | ACK |
| Previously processed notification or attempt | ACK |
| Outdated retry cycle | ACK |
| Transient failure with retries available | Publish delayed retry, then ACK |
| Permanent delivery failure | NACK without requeue |
| Maximum retry count reached | NACK without requeue |
| Unexpected notification sender failure | NACK without requeue |
| Invalid JSON | NACK without requeue |
| Invalid notification message | NACK without requeue |
| Unexpected infrastructure error | NACK with requeue |
| Retry publishing error | NACK with requeue |
| Cancelled message processing | Leave unacknowledged |

Terminal delivery failures are persisted before the corresponding message is rejected.

Messages requiring automatic retry are acknowledged after the retry publish operation completes.

The current acknowledgement strategy does not guarantee reliable message transfer between queues under every failure condition because publisher confirms and transactional messaging mechanisms have not yet been implemented.

## Basic Idempotency and Redelivery

NotificationHub currently implements basic duplicate processing protection:

- Successfully completed notifications are not processed again.
- Previously completed attempts are not executed again.
- Incomplete attempts are reused when messages are redelivered.
- RabbitMQ redelivery does not increase the application-level retry count.
- Previously failed attempts can restore their processing outcome without executing the sender again.
- Attempts superseded by newer attempts within the same cycle are skipped.
- Messages from older retry cycles are acknowledged without executing the sender.
- A unique database index prevents duplicate attempt records for the same notification, retry cycle, and retry count.

These mechanisms provide basic duplicate processing protection but do not guarantee exactly-once notification delivery.

Concurrent duplicate processing, external delivery side effects, and database-to-broker consistency require additional reliability mechanisms.

## Graceful Shutdown

The Worker implements cooperative graceful shutdown to reduce interruption of active message processing.

- Stop accepting new messages.
- Allow active message processing to complete.
- Apply a shared 30-second graceful shutdown budget.
- Request cancellation when the shutdown deadline is reached.
- Dispose consumer channels and release resources.
- Allow unacknowledged messages to become eligible for redelivery when their channels close.

Completed delivery results are persisted using a separate, bounded cancellation token to reduce the risk of losing completed attempt results during application shutdown.

The shutdown budget is cooperative and does not guarantee that unresponsive operations will terminate within 30 seconds or that all cleanup will finish within the 45-second host shutdown timeout.

## Database Design

NotificationHub uses SQL Server with Entity Framework Core Code First.

### Notifications

Stores notification content, recipient information, notification type, lifecycle status, and the current processing cycle.

### NotificationAttempts

Stores individual notification processing attempts, historical retry cycles, retry counts, execution results, error messages, and processing timestamps.

```mermaid
erDiagram
    Notifications ||--o{ NotificationAttempts : contains

    Notifications {
        guid Id PK
        byte Type
        string Recipient
        string Subject
        string Content
        byte Status
        int CurrentRetryCycle
        datetime CreatedAt
        string CreatedBy
    }

    NotificationAttempts {
        long Id PK
        guid NotificationId FK
        int RetryCycle
        int RetryCount
        bool IsSuccessful
        string ErrorMessage
        datetime StartedAt
        datetime CompletedAt
        string CompletedBy
    }
```

### Database Constraints and Indexes

- Primary key on Notifications.Id
- Primary key on NotificationAttempts.Id
- Foreign key relationship between Notifications and NotificationAttempts
- Composite index on notification status and creation date
- Unique composite index on NotificationId, RetryCycle, and RetryCount
- Default retry cycle value of zero
- Nullable attempt result and completion fields for incomplete processing attempts
- UTC timestamps for notification and attempt tracking

The composite unique index allows retry counts to restart from zero during each manual retry cycle without conflicting with historical attempts.

### Migration Rollback Limitation

The AddNotificationRetryCycle migration preserves existing notification and attempt records when applied.

Rolling back this migration may fail if multiple retry cycles contain identical retry counts for the same notification, because the previous unique index cannot represent these records.

A controlled rollback strategy is required once multiple retry cycles exist. Historical attempt records must not be deleted automatically to satisfy the previous schema.

## Notification Lifecycle

| Status | Value | Description |
|---|---:|---|
| Pending | 0 | Notification created or a new manual retry cycle initiated |
| Queued | 1 | Publisher operation completed |
| Processing | 2 | Notification is being processed |
| Succeeded | 3 | Notification successfully processed |
| Retrying | 4 | A transient failure occurred and another attempt is required |
| Failed | 5 | Notification reached a terminal delivery failure within its current cycle |

```mermaid
stateDiagram-v2
    [*] --> Pending

    Pending --> Queued: Publish operation completed
    Pending --> Processing: Worker consumes early
    Queued --> Processing: Message consumed

    Processing --> Succeeded: Delivery succeeded
    Processing --> Retrying: Transient failure
    Processing --> Failed: Permanent failure or retries exhausted

    Retrying --> Processing: Retry message consumed

    Failed --> Pending: Manual retry / Increment cycle

    Succeeded --> [*]
```

Status updates performed after publishing are conditional to prevent the API from overwriting a notification state that has already been advanced by the Worker.

## API Endpoints

| Method | Endpoint | Description |
|---|---|---|
| POST | /api/notifications | Create and publish a notification |
| GET | /api/notifications | Retrieve all notifications |
| GET | /api/notifications/{id} | Retrieve notification details and processing attempts |
| POST | /api/notifications/{id}/retry | Initiate a new processing cycle for a failed notification |

### Create Notification

**Request**

```json
{
    "type": 1,
    "recipient": "test@example.com",
    "subject": "NotificationHub Test",
    "content": "This is a test notification."
}
```

**Example Response — 202 Accepted**

```json
{
    "id": "550e8400-e29b-41d4-a716-446655440000",
    "status": 1,
    "currentRetryCycle": 0,
    "createdAt": "2026-12-30T10:00:00Z"
}
```

### Manual Retry

**Request**

```http
POST /api/notifications/550e8400-e29b-41d4-a716-446655440000/retry
```

No request body is required.

**Example Response — 202 Accepted**

```json
{
    "id": "550e8400-e29b-41d4-a716-446655440000",
    "status": 1,
    "currentRetryCycle": 1,
    "createdAt": "2026-12-30T10:00:00Z"
}
```

The original notification ID and creation timestamp are preserved.

The returned status reflects the notification state observed when the response is generated. It may differ from Queued if the Worker has already started or completed processing.

### Notification Types

| Type | Value |
|---|---:|
| Email | 1 |
| SMS | 2 |
| Push | 3 |

### HTTP Status Codes

| Status Code | Description |
|---|---|
| 200 OK | Notification data successfully retrieved |
| 202 Accepted | Notification accepted for asynchronous processing |
| 400 Bad Request | Invalid request or validation failure |
| 404 Not Found | Notification not found |
| 409 Conflict | Notification is not eligible for manual retry or its state has changed |
| 500 Internal Server Error | Unexpected application error |

## Getting Started

### Prerequisites

- .NET 10 SDK
- SQL Server
- RabbitMQ Server
- Erlang/OTP compatible with the installed RabbitMQ version
- Entity Framework Core CLI tools
- Visual Studio or another .NET-compatible IDE

### Installation

Clone the repository:

```bash
git clone https://github.com/CanDemirbuken/NotificationHub.git
cd NotificationHub
```

Restore dependencies:

```bash
dotnet restore
```

Configure the SQL Server connection string and RabbitMQ settings for both the API and Worker applications.

Use environment-specific configuration or user secrets for sensitive configuration values.

Apply database migrations:

```bash
dotnet ef database update --project NotificationHub.Infrastructure --startup-project NotificationHub.API
```

### RabbitMQ Topology Compatibility

The current topology introduces dead letter arguments on existing main queues.

RabbitMQ does not allow an existing queue to be redeclared with incompatible queue arguments.

For local development environments, existing empty queues can be recreated using the updated topology.

Production environments require a controlled topology migration strategy to preserve existing messages and avoid service disruption.

### Running the Application

Start the API:

```bash
dotnet run --project NotificationHub.API
```

Start the Worker in a separate terminal:

```bash
dotnet run --project NotificationHub.Worker
```

Open Swagger using the application URL displayed in the API terminal.

RabbitMQ Management UI:

```text
http://localhost:15672
```

The RabbitMQ Management plugin must be enabled.

The API and Worker initialize the shared RabbitMQ topology independently, allowing either application to start first.

### Testing the Application

1. Start SQL Server and RabbitMQ.
2. Start the API and Worker applications.
3. Create a notification using Swagger.
4. Observe the Worker processing logs.
5. Retrieve notification details using the GET endpoint.
6. Verify notification status, retry cycles, and attempt records.
7. Monitor exchanges, queues, and consumers using RabbitMQ Management.
8. For failure scenarios, verify delayed retry routing and dead letter handling.
9. Use the manual retry endpoint for notifications in the Failed status.
10. Verify that historical attempts remain available after a new retry cycle is initiated.

### Running Failure Simulation Tests

Start the Worker in Development explicitly (PowerShell):

```powershell
$env:DOTNET_ENVIRONMENT = "Development"
dotnet run --project NotificationHub.Worker --no-launch-profile
```

Verify that the Worker logs `Hosting environment: Development`. Use the recipient values in the Development-Only Failure Simulation section with the corresponding notification type in Swagger.

To verify that failure injection is disabled, stop the Worker and restart it with:

```powershell
$env:DOTNET_ENVIRONMENT = "Production"
dotnet run --project NotificationHub.Worker --no-launch-profile
```

The `--no-launch-profile` option prevents launch profile environment settings from overriding the shell setting. Verify the environment in the Worker logs. This is a local environment-mode test, not a production deployment.

When publishing test messages directly through RabbitMQ Management, use the PascalCase property names of `NotificationMessage` (for example, `NotificationId`, `Type`, `Recipient`, `Content`, `RetryCycle`, and `RetryCount`). The consumer uses the native JSON contract; Swagger request JSON uses camelCase.

## Integration Verification

### Producer and Consumer Verification

Manual integration verification was performed during the producer and consumer development milestones.

| Scenario | Result |
|---|---|
| Notification creation and publishing | Passed |
| Email notification processing | Passed |
| SMS notification processing | Passed |
| Push notification processing | Passed |
| Concurrent notification processing | Passed |
| Notification status persistence | Passed |
| Notification attempt tracking | Passed |
| Live API-to-Worker processing | Passed |
| Incomplete attempt reuse | Passed |
| Message redelivery | Passed |
| Idle worker shutdown | Passed |
| Active processing completion during shutdown | Database result verified |

### Retry and Dead Letter Verification

Manual integration verification completed during M04 on December 30, 2026.

| Scenario | Result |
|---|---|
| Declaration of three exchanges and fifteen queues | Passed |
| Retry TTL and main queue dead letter configuration | Verified |
| Email 10-second retry queue expiration and routing | Passed |
| Retry cycle database migration | Completed |
| Email retry-once and retry-twice | Passed; two and three attempts respectively |
| Email retry exhaustion | Passed; four failed attempts and DLQ routing |
| Email retry delays | Passed; approximately 10, 30 and 60 seconds |
| Email permanent and unexpected failure | Passed (developer-confirmed) |
| SMS automatic retry | Passed; two attempts |
| Push automatic retry | Passed; three attempts with 10/30-second delays |
| SMS and Push permanent failure | DLQ routing verified for both; Push attempt details verified |
| Manual retry and historical attempt preservation | Passed |
| Manual retry of a successful notification | HTTP 409 verified |
| Concurrent manual retry | One HTTP 202 and one HTTP 409 from the atomic update guard; one new cycle and attempt |
| Manual retry of a nonexistent notification | HTTP 404 verified |
| Outdated retry cycle | Skip and ACK verified in Worker logs; existing attempts and DLQ count unchanged |
| Invalid JSON and invalid message routing | DLQ routing verified; initial individual validation branches not isolated |
| Missing notification record | Expected exception and rejection without requeue verified |
| Future retry cycle | Expected exception and rejection without requeue verified |
| Invalid retry count | Expected exception and rejection without requeue verified |
| Notification type mismatch | Expected exception and rejection without requeue verified |
| Production environment failure injection disabled | Passed for all three senders; one successful attempt each, cycle/count zero |
| Solution build and Git diff check | Passed |
| External static code and architecture review | Approved with minor fixes; no M04 code closure blockers reported |

The four targeted invalid-message tests increased the Email DLQ count from 9 to 13. Their expected exception messages and `Requeue: False` were verified individually using Worker logs and PascalCase payloads. Database attempt counts were not independently queried for these four tests.

The review was static; build and runtime verification were performed separately by the developer. These are manual functional checks, not automated integration tests or proof of production-grade reliability. Full regression verification, retry publishing failures, broker outages, multi-worker races, and other infrastructure failure scenarios remain open for later milestones.

## Architectural Decisions & Trade-offs

NotificationHub intentionally prioritizes explicit implementation, understandable architecture, and incremental development over premature abstraction.

### Native RabbitMQ Client

The project uses RabbitMQ.Client directly instead of a higher-level messaging framework.

This exposes connection management, channel lifecycle, exchange declarations, queue bindings, message acknowledgements, retry routing, and failure handling explicitly.

**Trade-off:** More infrastructure code must be maintained by the application.

### Single Worker with Independent Consumers

A single Worker Service manages independent consumers for Email, SMS, and Push notifications.

This provides concurrent processing without introducing separate deployment units for each notification type.

**Trade-off:** All consumers share the same application process, limiting independent scaling and process-level failure isolation.

### Full Payload Message Contracts

Messages contain a snapshot of the notification content and recipient information required for delivery.

The sender uses the message payload rather than the persisted notification content. The Worker still loads the notification record from SQL Server for lifecycle management, retry cycle validation, and attempt tracking.

**Trade-off:** Message payloads are larger and contain notification data that must be protected through appropriate broker access controls and retention policies.

### Independent Publishing Channels

Each publishing operation creates and disposes its own channel while reusing a centralized RabbitMQ connection.

This avoids concurrent publishing through a shared channel and simplifies resource ownership.

**Trade-off:** Channel creation introduces additional overhead compared with carefully managed reusable publishing channels.

### Native TTL and Dead Letter Retry Mechanism

Delayed retries are implemented using queue-level message TTL and dead letter exchanges.

No external delayed message plugin or application-level scheduling infrastructure is required.

**Trade-off:** Retry intervals are tied to the declared topology and are not dynamically calculated for each notification.

### Dedicated Fixed-TTL Retry Queues

Each notification type has separate retry queues for 10-second, 30-second, and 60-second delays.

This avoids mixing different message expiration intervals within a single retry queue and reduces expiration-related head-of-line blocking.

**Trade-off:** The number of queues increases as notification types and retry intervals increase.

### Explicit Queue Arguments Instead of RabbitMQ Policies

TTL and dead letter settings are declared directly in the shared topology initializer.

This makes the messaging topology explicit, reproducible, and easier to understand from the source code.

**Trade-off:** Changing queue arguments may require queue recreation or controlled migration. RabbitMQ policies provide greater operational flexibility and should be considered for production deployments.

### Dedicated Dead Letter Queues

Each notification type has its own dead letter queue.

This provides failure isolation and simplifies operational inspection.

**Trade-off:** Additional queues require monitoring and retention management.

### Passive Dead Letter Queues

Dead letter queues are not automatically consumed or replayed.

Recovery is initiated explicitly through the manual retry API.

**Trade-off:** Operational intervention is required, and dead letter messages can accumulate without retention policies.

### Database-Backed Failure History

SQL Server stores notification lifecycle information and individual attempt results.

RabbitMQ dead letter queues retain rejected messages and broker-level dead letter metadata.

**Trade-off:** Failure information exists across two systems, and their consistency is not guaranteed under every failure condition.

### Retry Cycle Tracking

The current retry cycle is stored on the notification, while each attempt stores its historical retry cycle.

This allows the API to initiate a new cycle before the Worker creates an attempt and preserves the complete processing history.

**Trade-off:** The application must maintain logical consistency between the current notification cycle and historical attempt cycles.

### Atomic Database Updates for Manual Retry

Manual retry uses conditional SQL Server updates instead of application-level synchronization.

This protects against conflicting requests targeting the same failed notification cycle.

**Trade-off:** The database update and RabbitMQ publish operation are not part of a single atomic transaction.

### Separate Initial and Retry Publishers

Initial publishing and delayed retry publishing are handled by separate publisher implementations.

Each publisher has an explicit responsibility and its own routing rules.

**Trade-off:** Some serialization, channel management, and message property configuration code is duplicated.

### Direct Entity Framework Core Usage

Service implementations use NotificationDbContext directly instead of introducing additional repository or unit-of-work abstractions.

This keeps persistence operations explicit and avoids unnecessary architectural layers.

**Trade-off:** Service implementations depend directly on Entity Framework Core.

### Incremental Reliability Implementation

Publisher confirms, transactional outbox, advanced idempotency, and infrastructure recovery are intentionally addressed in a dedicated reliability milestone.

**Trade-off:** The current implementation demonstrates functional retry and dead letter patterns but does not yet provide production-grade end-to-end delivery guarantees.

### Independent Post-Commit Cancellation

After the initial notification creation or manual retry state transition is persisted, RabbitMQ publishing and the subsequent conditional status update use an independent cancellation token with a shared 10-second timeout. Response projection remains tied to the HTTP request token.

This prevents HTTP request cancellation from directly interrupting post-commit operations.

**Trade-off:** Processing may continue briefly after the client disconnects. The shared timeout may also expire before both operations complete. This approach reduces cancellation-related consistency risks but does not replace transactional messaging or the Transactional Outbox pattern.

### Development-Only Failure Injection

Recipient-based simulation makes retry, terminal failure, and manual recovery scenarios reproducible without external providers or additional API endpoints.

**Trade-off:** Test-specific recipient mappings reside in the simulated senders and require explicit Development environment selection. This mechanism is intended for the current portfolio scope, not real provider integration.

## Development Roadmap

### M01 - Architecture & Project Setup

- [x] Solution and project structure
- [x] Technology stack definition
- [x] Domain entities and enums
- [x] Database design
- [x] Entity Framework Core configuration
- [x] Initial database migration

### M02 - RabbitMQ Producer

- [x] RabbitMQ topology
- [x] Connection management
- [x] Publisher service
- [x] Request and response DTOs
- [x] Notification service
- [x] Notification controller
- [x] Integration verification

### M03 - RabbitMQ Consumer

- [x] Consumer architecture
- [x] Notification sender interface
- [x] Email, SMS, and Push sender implementations
- [x] Notification processing service
- [x] RabbitMQ consumer implementation
- [x] Message deserialization and validation
- [x] Custom exception handling
- [x] Per-message dependency injection scopes
- [x] Manual acknowledgements
- [x] Prefetch configuration
- [x] Basic idempotency protection
- [x] Incomplete attempt reuse
- [x] Cancellation handling
- [x] Consumer channel lifecycle management
- [x] Worker lifecycle management
- [x] Basic graceful shutdown
- [x] Functional integration verification

#### M03.8 - Code Review & Stabilization

- [x] Initial code review
- [x] Notification response status consistency improvements
- [x] Shutdown-related persistence improvements
- [x] UTC DateTime handling
- [x] Unused template code cleanup
- [x] Dependency and naming corrections
- [ ] Configuration and local secret management cleanup
- [ ] HTTP request file cleanup
- [ ] Final regression verification

### M04 - Retry & Dead Letter Queue

#### M04.1 - Retry Architecture & Policy

- [x] Retry architecture definition
- [x] Maximum retry count definition
- [x] Incremental retry delay definition
- [x] Exception classification strategy

#### M04.2 - RabbitMQ Topology

- [x] Retry exchange
- [x] Dedicated retry queues
- [x] Queue-level message TTL
- [x] Dead letter exchange
- [x] Dedicated dead letter queues
- [x] Basic topology verification

#### M04.3 - Processing Result & Retry Policy

- [x] Notification processing outcome
- [x] Notification processing result contract
- [x] Notification retry policy
- [x] Transient notification exception
- [x] Permanent notification exception
- [x] Retry-aware notification processing service

#### M04.4 - Delayed Retry Implementation

- [x] Retry publisher interface
- [x] RabbitMQ retry publisher
- [x] Retry routing key resolution
- [x] Retry message creation
- [x] Consumer retry integration
- [x] Retry-aware acknowledgement handling

#### M04.5 - Dead Letter Handling

- [x] Native dead letter routing
- [x] Permanent failure handling
- [x] Retry exhaustion handling
- [x] Invalid message rejection
- [x] Passive dead letter queue strategy

#### M04.6 - Manual Retry Implementation

- [x] Manual retry architecture
- [x] Retry cycle database design
- [x] Entity and migration changes
- [x] Message contract and response DTO changes
- [x] Cycle-aware processing and consumer adaptation
- [x] Publisher logging improvements
- [x] Notification service integration
- [x] Atomic manual retry state transition
- [x] Manual retry conflict handling
- [x] Manual retry API endpoint
- [x] External static code and architecture review
- [x] Independent post-commit cancellation for creation and manual retry
- [x] README corrections and documented limitations
- [x] Build verification and final review closure

#### M04.7 - Failure Simulation

- [x] Development-only failure simulation strategy
- [x] EmailSender failure simulation
- [x] Successful delivery after retry
- [x] Retry exhaustion simulation
- [x] Permanent and unexpected failure simulation
- [x] Manual retry simulation
- [x] SMS and Push failure simulation
- [x] Code review and build verification

#### M04.8 - Integration Verification

- [x] Automatic retry lifecycle and dead letter verification
- [x] Production environment verification
- [x] Manual retry and historical attempt preservation
- [x] Concurrent manual retry verification
- [x] Invalid message and DLQ verification
- [x] Stale and future retry cycle verification
- [x] Manual retry HTTP 404 and 409 verification
- [x] Final external static code and architecture review
- [x] README and milestone documentation

Full producer and consumer regression verification remains deferred under M03.8. Infrastructure failure verification remains in M05.

### M05 - Message Reliability

- [ ] Publisher confirms
- [ ] Mandatory publishing and unroutable message handling
- [ ] Advanced idempotent message processing
- [ ] Concurrent duplicate message handling
- [ ] Database and message broker consistency
- [ ] Transactional Outbox pattern evaluation
- [ ] Connection failure handling
- [ ] Consumer lifecycle and channel recovery
- [ ] Infrastructure failure retry strategy
- [ ] ACK/NACK failure recovery
- [ ] Dead letter delivery reliability evaluation
- [ ] Graceful shutdown hardening

### M06 - Monitoring & Testing

- [ ] Structured logging with Serilog
- [ ] Health checks
- [ ] Unit testing with xUnit
- [ ] Automated integration testing
- [ ] Comprehensive failure scenario testing
- [ ] Notification listing pagination
- [ ] Queue and dead letter monitoring
- [ ] Performance evaluation

### M07 - Portfolio & Documentation

- [ ] Final architecture documentation
- [ ] API documentation
- [ ] Usage examples
- [ ] Code quality review
- [ ] Final project review

## Engineering Principles

- SOLID Principles
- Clean Code
- Separation of Concerns
- Dependency Inversion
- Single Responsibility
- Thin Controllers
- Asynchronous Programming
- Explicit Resource Ownership
- Explicit Architectural Decisions
- Incremental Development
- KISS
- YAGNI

## Project Status

**Under Active Development**

**Completed Milestones:** 4 / 7 (functional scope; deferred items remain open)

**M03.8 Status:** M03 functional implementation completed; deferred stabilization and regression verification items remain open.

**Latest Completed Milestone:** M04 - Retry & Dead Letter Queue

**Next Milestone:** M05 - Message Reliability (not started)

The producer and consumer implementations are complete within their original functional scope.

NotificationHub currently implements:

- Asynchronous notification publishing
- Concurrent message consumption
- Simulated notification delivery
- Notification lifecycle management
- Processing attempt tracking
- Manual acknowledgements
- Delayed automatic retries
- Transient and permanent failure classification
- Dedicated dead letter queues
- Manual notification retry
- Retry cycle tracking
- Cycle-aware duplicate processing protection
- Atomic manual retry state transitions
- Cooperative graceful shutdown
- Development-only controlled failure simulation

M04 functional implementation, controlled failure simulation, manual integration verification, and final static review are complete. The final review reported no code blockers for M04 closure. Known reliability risks remain explicitly deferred to M05, and the M03.8 configuration, HTTP request file, and full regression cleanup items remain open.

### Current Limitations

- Notification delivery is simulated.
- Publisher confirms are not yet implemented.
- Unroutable messages are not explicitly handled through mandatory publishing.
- Completion of a publish operation does not guarantee broker acceptance.
- Database and message broker consistency is not guaranteed.
- Failed publishing operations may leave notifications in the Pending status.
- A manual retry publish failure may leave a new cycle pending without an automatic recovery mechanism.
- Duplicate retry messages may be published under certain failure conditions.
- Basic idempotency does not guarantee exactly-once delivery.
- Concurrent processing across multiple Worker instances requires additional protection.
- Infrastructure failures may cause repeated immediate redelivery.
- If persisting a delivery result fails, the sender may execute repeatedly without an application-level delay or retry limit.
- Notifications stuck in Pending or Retrying cannot currently be recovered through the API.
- Rolling back the retry cycle migration may fail when historical attempts exist across multiple retry cycles.
- Consumer lifecycle recovery requires further development.
- Classic queue dead letter routing does not guarantee reliable transfer under all broker failure conditions.
- Dead letter messages require operational inspection and retention management.
- Manual retry does not automatically remove historical dead letter messages.
- ACK/NACK failure recovery requires further development.
- Graceful shutdown requires additional failure and timeout testing.
- Raw exception messages may be stored and exposed through notification attempt details; error sanitization remains planned.
- HTTP error response formats are not fully consistent.
- Local configuration and secret management cleanup, HTTP request file cleanup, and full regression verification remain open.
- Comprehensive automated test coverage is not yet implemented.
- Authentication, authorization, frontend applications, and containerized deployment are outside the current project scope.

The current implementation demonstrates functional asynchronous notification processing, delayed retry architecture, dead letter handling, and manual retry management but does not yet guarantee production-grade end-to-end message delivery under all failure conditions.

## Author

**Yaşarcan Demirbüken**

Software Engineer | Backend Developer

GitHub: [CanDemirbuken](https://github.com/CanDemirbuken)
