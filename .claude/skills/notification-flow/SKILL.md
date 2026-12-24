---
name: notification-flow
description: How events move from a transaction through the outbox and RabbitMQ to WhatsApp, SMS and email without loss or double sending. Load before writing code that sends a message or adds an event or template.
---

# Notification flow

```
use case -> outbox (same transaction) -> publisher -> RabbitMQ -> consumer -> provider
```

## Add an event

1. Add the row to `docs/NOTIFICATIONS.md` section 2.
2. Insert the outbox record inside the transaction of the use case. The payload has ids only.
3. Add templates in `en`, `hi` and `bn`, with the same variables.
4. Test: the transaction rolls back, so there is no event. It commits, so there is one message for each person.

## Publisher

- Take a record with one atomic update: PENDING, `nextAttemptAt` in the past, and no active lease. Set `leaseUntil` to 30 seconds from now.
- Turn on publisher confirms, and mark SENT only after the confirm. A crash in between publishes it twice, so the consumer must handle duplicates.

## Consumer

- Insert the `notifications` record first, with status SENDING. The unique index on event, person and channel makes a duplicate stop here.
- A crash after the insert and before the send would lose the message. So a record that stays SENDING for more than 2 minutes is tried again. In rare cases a person gets a message twice, which is better than not at all.
- Acknowledge only after the result is saved. Set a prefetch limit.
- Load name, phone and language now, not earlier. If the person was erased, or the booking has changed since, skip and record why.

## Fallback

- WhatsApp consent missing: start with SMS.
- WhatsApp fails: send SMS at once.
- WhatsApp accepted but not delivered in 2 minutes: send SMS. Do this with a scheduled record in MongoDB, never with a sleeping task.
- Invalid number: do not retry.

## Never

- Send from a controller or a transaction. The only exception is the OTP.
- Put a name, phone or message text in the outbox, the queue or a log.
- Name the specialty in a message.
- Use the real provider outside production. `Messaging__Provider=fake` is the default.
