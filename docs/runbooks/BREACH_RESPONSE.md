# Runbook: Suspected Data Breach

The clock starts when anyone in the team becomes aware, not when it is proven.

| Role | Name | Phone |
|---|---|---|
| Incident lead | TO FILL | TO FILL |
| Backup lead | TO FILL | TO FILL |
| Lawyer | TO FILL | TO FILL |
| Grievance contact | TO FILL | TO FILL |

## First hour
1. Write down the time, who noticed, and what was seen.
2. Contain it: block the account or address, rotate the leaked secret, take the affected service offline if needed.
3. **Keep evidence.** Copy logs and take a server snapshot before rebuilding anything.
4. Call the incident lead and the lawyer.

## Within 6 hours
5. Decide whether this is a listed CERT-In incident type. If yes, send the report to CERT-In.
6. List the affected data, people and period from audit and access logs.

## Without delay, and in detail within 72 hours
7. Tell the Data Protection Board: first notice without delay, full details within 72 hours. This duty applies from 13 May 2027. Before that, ask the lawyer.
8. Tell every affected person without delay, in plain words: what happened, what it may mean, what we did, what they should do, who to contact.

## After
9. Restore from a clean state, apply the erasure list, watch closely for two weeks.
10. Write a review without blame within 10 days, and add a test that would have caught the cause.

## Message to affected people

> We found that some of your information on {productName} was seen by someone who should not have seen it. It happened on {date}. The information was: {dataList}. We do not store medical records, so none were involved. We have {actionTaken}. We suggest you {advice}. For questions, contact {grievanceContact}.

## Practice

Run a table exercise before launch and every 6 months. Example: "A staff laptop with an admin session is stolen on Saturday night." Record the time taken for steps 1 to 8.

| Date | Scenario | Time taken | Fixes |
|---|---|---|---|
| | | | |
