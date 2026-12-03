# Ticket System — Presentation Script (3 December 2026)

**Total: ~60 minutes** = about 35 min slides → 20 min live demo → 5–10 min next steps and questions.

**How to use this file**
- **Say:** is what you say out loud. Use your own words; you don't need to read it exactly.
- `[ACTION]` is something you do: click, switch window, type.
- ⏱ is the time you should have reached at the end of each part. If you're late, use the **Skip if late** notes.

---

## Before you start (morning of the talk)

**Run the app**
- [ ] Start the API (`dotnet run` in `API/`) and the website (`npm run dev` in `client/`).
- [ ] Check the API connects to MongoDB Atlas: sign in once. If it fails, check the internet / Atlas network access.
- [ ] Open `http://localhost:5001/hangfire`: both recurring jobs are listed (`close-expired-tickets`, `email-unread-updates`).

**Accounts and windows**
- [ ] **Window 1 (left), normal browser:** the customer. Have a **new email address** ready for the live sign-up, and that inbox open in another tab.
- [ ] **Window 2 (right), private window:** the agent of the category you'll use (e.g. "Technical"), already signed in.
- [ ] **Window 3, another browser or profile:** the admin, already signed in.
- [ ] Browser tabs ready: the slides, `/hangfire`, `/swagger`.

**Demo data**
- [ ] A ticket that is **Resolved with `resolvedAt` 8 days ago** (edit it in Atlas), so "Trigger now" closes it.
- [ ] On the desktop: `screenshot.png` (valid) and `animation.gif` (to be refused).

**Screen**
- [ ] Browser zoom 125–150%, desktop notifications off, phone silent.
- [ ] **Backup:** screenshots or a short screen recording of the demo, in case the network fails.

---

## Intro (slides 1–2) ⏱ 2 min

**Slide 1 — Cover**
Say: "Good morning everyone. I'm NourElhoda, and today I'll show you the Ticket System: a support desk for customers, agents and admins. We'll see what we built, how we built it, the technical choices, and then a live demo on the website."

**Slide 2 — Agenda**
Say: "Six parts: the idea, how we built it, the product, tools and architecture, what happens behind the scenes, and the live demo. About 35 minutes of slides and 20 minutes of demo. Feel free to interrupt with questions."

---

## Part 1 — The idea (slides 3–4) ⏱ 4 min

**Slide 3 — Part title**
Say: "Let's start with the idea."

**Slide 4 — One place to ask for help**
Say: "The starting idea was a web-based support ticket system. The problem: requests get lost in email and chat, and nobody knows the status. Our answer: every request becomes a ticket, with an owner and a status. There are three roles: customer, agent and admin. Each one sees only their part."

---

## Part 2 — How we built it (slides 5–10) ⏱ 10 min

**Slide 5 — Part title**
Say: "How did we build it? In two phases, with a clear process."

**Slide 6 — Two phases**
Say: "Phase 1 was the core system: accounts, tickets, automatic assignment, and admin. It took about a week and a half, at two to four hours a day. Phase 2 added eight features on top in about one week. It was faster because the foundation and the process were already there."

**Slide 7 — Spec Kit**
Say: "We used Spec Kit: write it down first, then build. For each feature: specify what and why, clarify the open questions, plan the design, break it into small tasks, then implement. Every rule is written down, so the code and the docs agree. We also built with AI assistance: Spec Kit for planning and Claude Code for writing code. Every change was reviewed and checked by us."

**Slide 8 — Phase 1: the core system**
Say: "Phase 1 is a complete help desk: accounts with email verification, the full ticket flow, agent queues with automatic assignment, admin management, a dashboard, and every permission checked on the server."

**Slide 9 — Phase 2: eight features**
Say: "Phase 2 added the features that make it pleasant to use: re-open with a reason instead of a new ticket, image attachments, a live notification bell, background jobs with Hangfire, emails only for unread updates, and automatic closing after seven days."

**Slide 10 — How we checked quality**
Say: "How do we know it works? Rules are numbered in the spec before coding. Every change must build with zero errors and zero warnings. We walked through eleven test scenarios in two browsers, with real emails. The honest gap: no automated tests yet. That's the first next step."

---

## Part 3 — The product (slides 11–18) ⏱ 17 min

**Slide 11 — Part title**
Say: "Now the product itself."

**Slide 12 — What each user sees**
Say: "The customer submits tickets with screenshots, chats with the agent, and can re-open within seven days. The agent has a queue, replies, moves the status and can reassign. The admin sees everything: dashboard, users, categories. The server decides what each person may do; the website only shows the allowed buttons."

**Slide 13 — The first admin**
Say: "A chicken-and-egg problem: sign-up only creates customers, so nobody can make themselves an admin. But on day one there is no admin to invite anyone. So when the API starts, it checks: is there an admin? If not, it creates one from private settings, with a hashed password."

**Slide 14 — From Open to Closed**
Say: "Five states. The agent moves a ticket forward: Open, In Progress, Resolved. After that the customer has seven days to re-open it with a reason. If they do nothing, the system closes it automatically. Closed is final: a new problem means a new ticket."

**Slide 15 — One ticket, start to finish**
Say: "One ticket: the customer submits, it's assigned instantly to the category's default agent, the agent works and chats live, resolves it, and the customer decides: re-open, or let it close by itself."

**Slide 16 — One response, shaped per person**
Say: "This is the real JSON the API returns. One request gives the page everything, including a 'permissions' object worked out for whoever is asking. On the same ticket the customer and the agent get different permissions, and the website simply shows the buttons that are true."

**Slide 17 — Success codes**
Say: "200 means here is the data. 201 means something new was created. 202 means we got it, check your email: we answer the same whether the email exists or not, so nobody can find out who is registered. 204 means done, nothing to return."
Skip if late: just say "four success codes, each with one meaning", then move on.

**Slide 18 — Error codes**
Say: "Errors always have the same shape: a code and a message. 400 wrong field, 401 not signed in, 403 not allowed or email not verified, 404 not found, also for 'not yours', so nobody can discover other people's tickets. 422 is the biggest group: a business rule says no. 500 and 503 are our side, and the user never sees internal details."

---

## Part 4 — Tools & architecture (slides 19–27) ⏱ 25 min

**Slide 19 — Part title**
Say: "Next, the technology."

**Slide 20 — Tools**
Say: "React and Tailwind for the website, .NET 10 for the API, MongoDB Atlas and Cloudinary, both free and already in the cloud. SignalR for live updates, Hangfire for background jobs, SMTP for email, Spec Kit for planning, and Swagger UI to try the API. Everything has a free plan, so the cost to start is zero."

**Slide 21 — Swagger UI**
Say: "Swagger UI is generated from our code, so it can't go out of date. You can sign in and try any endpoint in the browser, and see the exact JSON and error codes. It's only on in development."
Skip if late: show it in the demo instead.

**Slide 22 — Why NoSQL**
Say: "NoSQL was in the original idea, and MongoDB fits: a ticket and its images are one document, so one read. Phase 2 added fields without any migrations, and everything is JSON from the website to the database. The trade-offs, no joins and no foreign keys, are small for us, and we handle them in the services."

**Slide 23 — One project, clear layers**
Say: "The API is one project with clear layers: controllers receive requests, services hold the business logic, helpers hold pure rules, models describe the data, and infrastructure talks to MongoDB, Cloudinary, email and the jobs."

**Slide 24 — Three tiers (next step)**
Say: "What we'd improve next: split it into at least three tiers, each its own project. The Presentation layer only speaks HTTP. The Business Logic layer makes every decision but knows nothing about MongoDB. The Data Access layer is the only place that knows the database. Then the compiler itself stops a controller from querying the database, and the business logic is easy to unit-test."

**Slide 25 — Adding a new entity**
Say: "Here's how the layers help. If customers should rate a closed ticket, a new Feedback entity, we go inside out: spec, entity, database index, request shapes, the rule, the service, the controller, register it, then the website. It builds cleanly at every step."
Skip if late: one sentence: "Adding something new follows the layers, inside out."

**Slide 26 — How the data connects**
Say: "Five collections: users, categories, tickets, comments, notifications. Images aren't a collection: their details live inside the ticket or comment, and the files are in Cloudinary."

**Slide 27 — Security**
Say: "Security is a habit in every layer: every rule is checked on the server, lists always start from what this person may see, passwords are hashed, links are one-time and expire, and the sign-in cookie can't be read by page scripts. Files are checked by their bytes and stored privately. Honest note: rate limiting and account lockout are not in this version."

---

## Part 5 — Behind the scenes (slides 28–50) ⏱ 37 min

**Slide 28 — Part title**
Say: "Now three real needs and how we met them: live updates, background jobs, and images."

### Story 1: Live updates

**Slide 29 — Title**
Say: "First: live updates."

**Slide 30 — Sara can't see what's happening**
Say: "Meet Sara, a customer. Ahmed, the agent, replies, but Sara's page doesn't change until she refreshes, on her laptop or her phone. She needs to see updates the moment they happen."

**Slide 31 — Why SignalR**
Say: "Polling wastes requests and is still late. Raw WebSockets mean rebuilding everything ourselves. Paid services cost money and send our data outside. SignalR is built into .NET, free, has rooms and auto-reconnect, and uses the same sign-in cookie."

**Slide 32 — A live line opens**
Say: "When Sara signs in, the website opens one SignalR connection that stays open. Each device gets its own connection id, and the server knows they're all Sara from her cookie."

**Slide 33 — Rooms**
Say: "Each ticket has a room. When Sara opens ticket 123, the server checks she may see it, then adds that connection to the room. When she leaves the page, only that connection leaves the room; her bell still works."

**Slide 34 — One change, every screen**
Say: "Ahmed changes the status. The API saves it, saves a notification, then sends two pushes: one to Sara, so the bell shows +1 on every device, and one to the ticket's room, so every open page reloads the ticket."

**Slide 35 — Who hears about what**
Say: "Every event goes to the person on the other side. Nobody is notified about their own action. And a notification still unread after an hour becomes an email, which brings us to background jobs."

### Story 2: Background jobs

**Slide 36 — Title**
Say: "Second: work with no button to click."

**Slide 37 — The problem**
Say: "Resolved tickets piled up because nobody closed them. And customers got an email for every single event. Neither has a user to click a button, so we added scheduled jobs."

**Slide 38 — By hand first, then Hangfire**
Say: "We built this twice. First by hand, with a timer every minute. It worked, but everything was in memory: a restart forgot it, there was no history, and two servers would send the same email twice. Then we moved to Hangfire. Our ticket and email code didn't change. Hangfire saves the schedule in MongoDB, retries, keeps history, has a dashboard, and runs each job once even with several servers."

**Slide 39 — How Hangfire runs it**
Say: "When the API starts, it saves the two schedules and runs both once. The scheduler checks when a job is due and puts it in the queue. A worker takes it, creates fresh services, and calls our method. The result is saved."

**Slide 40 — The dashboard**
Say: "This is the dashboard: our two schedules, daily at midnight and hourly, when they run next, and how the last run went. 'Trigger now' runs a job immediately. I'll use it in the demo."

**Slide 41 — Retried if it fails, deleted when done**
Say: "A successful run is kept for one day, then deleted automatically. A failed run is retried, a little later each time; our email jobs try three times, about one to four minutes in total. If all tries fail, the job stays on the dashboard until someone presses Requeue or Delete."

**Slide 42 — Two kinds of job**
Say: "For emails we use two kinds of job. On the left, a recurring job: the clock starts it every hour and it sends the unread-updates email. On the right, a queued job: a request starts it once, for sign-up, forgot password and invitations. The API answers immediately and the email goes out seconds later. In both cases the user never waits for the mail server."

**Slide 43 — Close tickets automatically**
Say: "Task one: once a day, tickets resolved for seven days are closed, with 'System' as the actor, and the customer gets a notification."

**Slide 44 — One overview instead of an exploding inbox**
Say: "Task two: before, an email for every event. Now, one overview email per person, only for updates still unread after an hour. If she read it in the app, no email at all."

### Story 3: Images

**Slide 45 — Title**
Say: "Last story: images."

**Slide 46 — The need and the risks**
Say: "A screenshot says more than a paragraph. But files bring risks: huge files, a virus renamed to .png, private screenshots, and half-saved posts. So: JPG and PNG only, 5 MB each, up to 5, checked by content, stored privately, all or nothing."

**Slide 47 — We trust the bytes, not the name**
Say: "Every image starts with fixed bytes. A PNG always starts 89 50 4E 47. A program renamed to invoice.png starts 4D 5A, so it's refused. A name can be faked; the bytes can't."

**Slide 48 — Stored privately, all or nothing**
Say: "Check every file, upload to Cloudinary as 'authenticated', then save the ticket. If saving fails, we delete the uploaded images, so there are no half posts."

**Slide 49 — Nobody can edit our image links**
Say: "Why 'authenticated'? With Cloudinary's default, anyone can edit a link, change the size to 5000 by 5000, and Cloudinary would make that new version and count it against our free plan. A script could use up our quota. With 'authenticated', the size is part of the signed text, so an edited link gets 401. Only our two versions can exist."

**Slide 50 — We wait for the upload, on purpose**
Say: "You might ask: why isn't the upload a background job too? A job is saved as JSON in MongoDB, so it can't carry 25 MB of files. If it failed later, the ticket would stay without its screenshots. And the page needs the image right away. Emails fit a job; uploads don't."

---

## Part 6 — Live demo (slides 51–52, then the browser) ⏱ 57 min

**Slide 51 — Part title**
Say: "Enough slides. Let's see it working."

**Slide 52 — Let's see it on the website**
Say: "I'll go through it as a customer, an agent and an admin, with the customer on the left and the agent on the right."
`[SWITCH TO THE BROWSER]`

### Demo step 1 — Customer signs up (4 min)
1. `[LEFT]` Open **Register**, fill in the form with the new email, submit.
   Say: "The account is created and the API answers immediately. The verification email is a queued Hangfire job."
2. Try to **sign in** straight away, which is refused: "Verify your email to sign in".
   Say: "Unverified accounts can't sign in. The page offers to send the link again."
3. Open the inbox tab. The email is already there. Click the link, then sign in.
   Say: "It arrived within seconds."
4. **New ticket**: title, description, category. First attach `animation.gif`.
   Say: "A GIF isn't allowed, and the message names the file."
   Remove it, attach `screenshot.png`, submit.
   Say: "The ticket is assigned automatically to the category's agent."

### Demo step 2 — Agent works live (4 min)
5. `[RIGHT]` Point at the **bell**: it shows +1 without refreshing.
   Say: "That's SignalR."
6. Open the ticket and click the thumbnail to show the image full screen.
7. Write a **reply**.
   `[LEFT]` Say: "The reply appears on the customer's screen live, no refresh."
8. `[RIGHT]` **Start work**, then **Resolve**.

### Demo step 3 — Customer re-opens (3 min)
9. `[LEFT]` Point at "**You can re-open until …**".
   Say: "Seven days from now."
10. **Re-open** with a reason.
    `[RIGHT]` Say: "The agent sees 'Re-opened' and gets a notification."

### Demo step 4 — Background jobs (3 min)
11. Open the `/hangfire` tab, then **Recurring jobs**.
    Say: "Our two schedules."
12. **Trigger now** on `close-expired-tickets`. Open the prepared ticket (resolved 8 days ago).
    Say: "It's now Closed, by System, and it can't be re-opened."
13. Open **Jobs → Succeeded**.
    Say: "Here is every run, including the verification email from a few minutes ago."

### Demo step 5 — Admin (4 min)
14. `[ADMIN WINDOW]` **Dashboard**.
    Say: "Tickets by status and priority."
15. **Users**: show the tabs (All, Customers, Agents, Admins). Then **Invite** a user.
    Say: "The invitation email is also a queued job."
16. **Categories**: delete a category, then **restore** it. On the admin ticket list, tickets in a deleted category are highlighted in red.

### Optional — Swagger (1 min, only if there is time)
17. Open `/swagger`, `POST /auth/login`, **Try it out**.
    Say: "The same API the website uses."

`[SWITCH BACK TO THE SLIDES]`

**If something breaks during the demo:** stay calm and say "This is the joy of live demos." Then show your backup screenshots or recording and keep talking about the same point.

---

## Close (slides 53–54) ⏱ 60 min

**Slide 53 — Ready to grow**
Say: "What's next? Automated tests first. Then 'remove an agent': block their sign-in and move their tickets, but keep their history. Deploying is easy because the database and images are already in the cloud. And the three-tier architecture we saw earlier."

**Slide 54 — Thank you**
Say: "Thank you! I'm happy to take your questions on the product, the timeline or the technical choices."

---

## Likely questions — short answers

| Question | Answer |
|---|---|
| Why MongoDB and not SQL? | A ticket with its images is one document; Phase 2 needed no migrations; JSON all the way; Atlas has a free tier. SQL would have worked too. |
| Why a cookie and not a JWT in local storage? | An HttpOnly cookie can't be read by page scripts, so an injected script can't steal it. SignalR uses the same cookie. |
| Can someone open an image link without signing in? | Yes, if they have the full link: the signature doesn't expire. But nobody can guess or edit a link, and our API only gives links to people allowed to see the ticket. |
| What if the email server is down? | Queued emails are retried 3 times (~1–4 min). After that the job shows as Failed on the dashboard, and the user can press "Send again". |
| What if we run two API servers? | Hangfire makes sure each job runs once. SignalR would need a shared "backplane" (e.g. Redis) so that pushes reach users on the other server. That isn't set up yet. |
| Why no automated tests? | A deliberate choice to move fast in this version. We used 11 manual scenarios and strict build checks. Tests are the first next step. |
| How much of it did AI write? | Claude Code wrote most of the code from our Spec Kit plans. We wrote the specs and rules, reviewed every change, and tested every scenario. |
| Why not upload images in a background job? | Slide 50: files are too big for a job, the user needs the image now, and all-or-nothing would break. |
| How long did it take? | Phase 1: about 1.5 weeks; Phase 2: about 1 week; both at 2–4 hours a day. |
| What would you do differently? | Start with automated tests and the three-tier split from day one. |
