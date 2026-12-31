# Walkthrough

Steps to try, with the result to expect from each. Start the app as described in the
[README](../README.md#run-it-locally) and open http://localhost:5173.

Open two browser windows, one of them private, so two people can be signed in at the same time. Each demo person
has a button on the sign-in page. The password is `demo1234`.

## A pump problem, from alarm to fix

| # | Who | Do this | Expect |
| --- | --- | --- | --- |
| 1 | **Priya Sharma**, production engineer | Open **Operations**. | Today's oil, gas and water against the 7-day average. Open alarms with the critical one first. The chip at the top says **Live telemetry**. |
| 2 | Priya | In **Wells**, open **GDG-02 Kookaburra 2**. | The pump card is cut short on the downstroke and the diagnosis says **Fluid pound**, about 58% fillage. The 3D pumpjack nods at the well's live strokes per minute. |
| 3 | Priya | Choose **Raise a predictive work order**. | The form already has the well, the type and what to do. After saving, it opens as **Raised**. |
| 4 | **Jack Murray**, field operator | Open **Work orders** and the one Priya raised. | No buttons: a field operator cannot review. |
| 5 | Priya | Open a work order that **someone else** raised and choose **Review**. | Status **Reviewed**, and the history shows her name. |
| 6 | **Sarah O'Connell**, supervisor | Open the reviewed work order and choose **Approve**. | Status **Approved**. On a work order she raised herself, **Approve** is missing: nobody approves their own work. |
| 7 | Jack | **Start work**, then **Complete** with a note. | **In progress**, then **Completed**. A note is required to complete. |

## A permit to work

| # | Who | Do this | Expect |
| --- | --- | --- | --- |
| 1 | Jack | In **Permits to work**, choose **Request permit**: hot work on any well. | **Gas test before work starts** is ticked and locked for hot work. The request is limited to 12 hours. |
| 2 | **Kirra Thompson**, HSE officer | Open the permit and choose **HSE check** with a gas reading of 12% LEL. | Refused: the reading must be below 10% LEL. |
| 3 | Kirra | Try again with 2% LEL. | Status **HSE checked**. |
| 4 | Sarah | **Approve**. | Status **Approved**. |
| 5 | Jack | **Activate on site**. | Status **Active** and the permit shows under **Live on site now**. Activation is refused more than 30 minutes before the permit's start time. |
| 6 | Jack | **Close** with a note. | Status **Closed**. |

## Safety and emissions

| # | Who | Do this | Expect |
| --- | --- | --- | --- |
| 1 | Anyone | Open **HSE**. | Days since a lost-time injury, TRIFR and LTIFR per million hours, the incidents by month and type. |
| 2 | Jack | **Report incident**: a kangaroo strike on an access road. | It joins the register as **Reported**. |
| 3 | Kirra | Open it, **Investigate**, then **Close with findings**. | Closing asks for a root cause and actions. |
| 4 | Anyone | Open **Emissions**. | Scope 1 by source each month, intensity in kg CO₂-e per GJ, and Brigalow and Gidgee against their Safeguard baselines. Mulga and Spinifex are below the threshold. |

## Roles and access

| # | Who | Do this | Expect |
| --- | --- | --- | --- |
| 1 | Anyone | On the sign-in page, open **New account** and register. | Signed in as a **Viewer**: every page can be read, nothing can be changed, and **Users & roles** is not in the menu. |
| 2 | **Tom Nguyen**, admin | In **Users & roles**, give the new person **Field operator**. | A confirmation, and a new line in the **Audit log**. His own role cannot be changed. |
| 3 | The new person | Click anywhere, or choose **Reload my role** in the user menu. | The new role applies at once, with no new sign-in. |
| 4 | Tom | Open any work order or permit. | No approve buttons: an admin manages people, not field work. |
| 5 | Sarah | Open **Users & roles**. | Only **Access model** and **Audit log**: a supervisor can read the audit log but not change roles. |

## Ask Outback

| # | Who | Do this | Expect |
| --- | --- | --- | --- |
| 1 | Priya | Open **Ask Outback** at the bottom right. | Two chips, **Which pumps need attention?** and **What does fluid pound mean?**, a box with **Send**, and **Close**. Under the title: the model, or "no AI model connected". |
| 2 | Priya | Click **Which pumps need attention?** | GDG-02 and the other pumps with a problem, with **Looked up: Pump diagnoses**. |
| 3 | Priya | Open well **GDG-02**, then the assistant. | The first chip is **Sum up well GDG-02**. Its answer gives the well's production, pump card and open work. |
| 4 | Sarah | Type **Approve WO-0003**. | "I can only look things up, so I cannot do that." Nothing changes. |
| 5 | Jack | Ask **What is the status of WO-9999?** | It says there is no such work order. |
| 6 | Anyone | Press **Esc**. | The panel closes. |

## Things to notice

- **Light and dark.** The sun or moon in the top bar switches theme. Charts, the map and the 3D scenes follow.
- **Reduced motion.** With reduced motion turned on in the operating system, the 3D scenes stand still and pages change without a turn.
- **3D on each menu.** Drag a scene to turn it. In **Wells**, click a well in the scene to open it. **Hide 3D** hides the
  scenes on every menu, and the browser remembers it.
- **The first visit to the hosted demo** can take longer while the free API wakes. The sign-in page starts waking it at once
  and shows **Waking the server…** until it answers, then **Server ready**.
