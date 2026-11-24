# CimCity Writing Style Guide

How to write CimCity content so it reads the same no matter who wrote it. Most of it is published in GitBook, so the GitBook rules here come with the exact markup to use.

## Table of Contents

1. [How this guide works](#1-how-this-guide-works)
2. [Quick rules](#2-quick-rules)
3. [Voice and tone](#3-voice-and-tone)
4. [Names and abbreviations](#4-names-and-abbreviations)
5. [Headings](#5-headings)
6. [Procedures and UI text](#6-procedures-and-ui-text)
7. [Links](#7-links)
8. [Images](#8-images)
9. [GitBook blocks](#9-gitbook-blocks)
10. [Numbers and punctuation](#10-numbers-and-punctuation)

---

## 1. How this guide works

- **The [Microsoft Writing Style Guide](https://learn.microsoft.com/en-us/style-guide/welcome/) is the default.** We build on Microsoft technology, and our readers are already used to how Microsoft writes. If this guide doesn't cover something, do what Microsoft says.
- **This guide wins when the two disagree.** Every place we differ is labelled:

| Label | Meaning |
|---|---|
| **MS** | Taken from the Microsoft Writing Style Guide. A source link is included. |
| **MS docs** | Taken from Microsoft *product* documentation, not the style guide. Configuration Manager and Intune naming are examples. |
| **GitBook** | How GitBook behaves, taken from GitBook's own documentation. A source link is included. |
| **CimCity** | Our own rule. Where it overrides Microsoft, the reason is given. |


---

## 2. Quick rules

The ten questions people ask most often.

| # | Rule | Do | Don't | Source |
|---|---|---|---|---|
| 1 | Write in US English. | license, color, prioritize | licence, colour, prioritise | [MS](https://learn.microsoft.com/en-us/style-guide/word-choice/use-us-spelling-avoid-non-english-words) |
| 2 | Write the product name as *CimCity*: one word, capital C twice. It has no short form. | CimCity | Cimcity, CIMCity, CIM City, Cim City | CimCity |
| 3 | Spell an abbreviation out on first use and put the short form in parentheses. | CimCity Publisher (Publisher) | Publisher, with no first mention in full | [MS](https://learn.microsoft.com/en-us/style-guide/acronyms) |
| 4 | Introduce Configuration Manager as *Microsoft Configuration Manager*. Write *Configuration Manager* after that. | Microsoft Configuration Manager … Configuration Manager | SCCM, System Center Configuration Manager, MECM | [MS docs](https://learn.microsoft.com/en-us/intune/configmgr/core/understand/configuration-manager-faq) · **Changed** |
| 5 | Introduce Intune as *Microsoft Intune*. Write *Intune* after that. | Microsoft Intune … Intune | MS Intune, MEM, Endpoint Manager | [MS docs](https://learn.microsoft.com/en-us/intune/fundamentals/what-is-intune) |
| 6 | Use sentence case for headings. | Configure the Publisher | Configure The Publisher | [MS](https://learn.microsoft.com/en-us/style-guide/scannable-content/headings) |
| 7 | Write UI names exactly as they appear on screen, in bold. | Select **Date Modified** (when the UI shows it that way) | Select "date modified" | [MS](https://learn.microsoft.com/en-us/style-guide/procedures-instructions/formatting-text-in-instructions) · **Changed** |
| 8 | Use *select*, not *click*. | Select **Save**. | Click on the Save button. | [MS](https://learn.microsoft.com/en-us/style-guide/procedures-instructions/describing-interactions-with-ui) |
| 9 | Link text is the title of the page you're linking to. | See [Configure the Publisher](#) | Click [here](#) | [MS](https://learn.microsoft.com/en-us/style-guide/urls-web-addresses) |
| 10 | Every screenshot and diagram needs alt text. Don't add captions. | `alt="Publisher Updates tab with Chrome selected."` | No alt text, or a caption under the image | [MS](https://learn.microsoft.com/en-us/style-guide/accessibility/alternative-text) · **CimCity** |

---

## 3. Voice and tone

Microsoft's [top 10 tips](https://learn.microsoft.com/en-us/style-guide/top-10-tips-style-voice) describe the voice we want: warm, relaxed, crisp and clear.

| Rule | Do | Don't | Source |
|---|---|---|---|
| Write to the reader as *you*. | You can deploy the update from Intune. | The administrator can deploy the update. | [MS](https://learn.microsoft.com/en-us/style-guide/grammar/person) |
| *We* means CimCity, and it's fine in *we recommend*. Never use *I* in docs. | We recommend a test group first. | I recommend a test group first. | [MS](https://learn.microsoft.com/en-us/style-guide/grammar/person) |
| Put the point first. | To patch Chrome, enable it on the **Updates** tab. | There are a number of ways that Chrome can be patched, and one of them is… | [MS](https://learn.microsoft.com/en-us/style-guide/top-10-tips-style-voice) |
| Start with a verb and cut *you can* where it adds nothing. | Filter the list by vendor. | You can filter the list by vendor. | [MS](https://learn.microsoft.com/en-us/style-guide/top-10-tips-style-voice) |
| Use active voice. | The Publisher downloads the update. | The update is downloaded by the Publisher. | [MS](https://learn.microsoft.com/en-us/style-guide/global-communications/writing-tips) |
| Use common contractions, but don't mix *can't* and *cannot* in the same piece. | it's, don't, you'll | it'll, there'd, Microsoft's (meaning *Microsoft is*) | [MS](https://learn.microsoft.com/en-us/style-guide/word-choice/use-contractions) |
| Write plain English for a global audience: no idioms, no Latin. | for example, that is | e.g., i.e., ad hoc, out of the box | [MS](https://learn.microsoft.com/en-us/style-guide/global-communications/writing-tips) |
| Only say *please* when the reader is being inconvenienced. | Restart the service. | Please restart the service. | [MS](https://learn.microsoft.com/en-us/style-guide/a-z-word-list-term-collections/p/please) |
| Use bias-free language. Use *they* for an unknown person. | primary/subordinate, stop responding | master/slave, hang, he/she | [MS](https://learn.microsoft.com/en-us/style-guide/bias-free-communication) |
| Use one word for one thing, every time. | computer (throughout) | computer, then machine, then box | [MS](https://learn.microsoft.com/en-us/style-guide/global-communications/writing-tips) |

---

## 4. Names and abbreviations

### Product names

These are the rules behind it:

- **Never shorten a product with no approved short form.**
- **Don't make up abbreviations from Microsoft product names.** Use only the ones listed in the A–Z ([MS](https://learn.microsoft.com/en-us/style-guide/acronyms)).
- **Add *Microsoft* the first time you mention a Microsoft product in body text.** Don't add it to Windows ([MS](https://learn.microsoft.com/en-us/style-guide/a-z-word-list-term-collections/m/microsoft)).

### Abbreviations

Spell the term out on first use, with the short form in parentheses. After that, use only the short form in the same article ([MS](https://learn.microsoft.com/en-us/style-guide/acronyms)).

- **Don't spell out well-known abbreviations.** USB, URL and FAQ are examples ([MS](https://learn.microsoft.com/en-us/style-guide/acronyms)).
- **Don't define a term in a heading.** Define it in the first sentence under the heading ([MS](https://learn.microsoft.com/en-us/style-guide/acronyms)).
- **Don't introduce a short form you only use once.** Write the full name instead ([MS](https://learn.microsoft.com/en-us/style-guide/acronyms)).

### Configuration Manager and Intune

| Product | First mention | After that | Never |
|---|---|---|---|
| Configuration Manager | Microsoft Configuration Manager | Configuration Manager. Use *ConfigMgr* only where space is short, such as tab titles and table headers. | SCCM, System Center Configuration Manager, MECM, Microsoft Endpoint Configuration Manager |

Configuration Manager naming follows Microsoft's [Configuration Manager FAQ](https://learn.microsoft.com/en-us/intune/configmgr/core/understand/configuration-manager-faq). Don't write *SCCM*: Microsoft has said [SCCM isn't an official acronym](https://learn.microsoft.com/en-us/archive/blogs/configmgr/sccm-is-not-the-official-acronym-for-configuration-manager-2007).

---

## 5. Headings

### Writing headings

- **Use sentence case.** Capitalize the first word and proper nouns only.
- **Don't end a heading with a period.** A question mark is fine.
- **Start task headings with a verb.** For example, *Configure the Publisher*.
- **Keep headings at the same level parallel.** Write them in the same grammatical form.
- **Put text between headings.** Don't stack two headings with nothing under the first.
- **Don't use *&* or *+*.** Write *and*.

Source: [MS](https://learn.microsoft.com/en-us/style-guide/scannable-content/headings).

| Do | Don't |
|---|---|
| Configure third-party updates | Configuring Third-Party Updates. |
| What's new in 2.1? | What's New & Improved |

### Heading levels in GitBook

GitBook's editor has three heading blocks: H1, H2 and H3 ([GitBook: Headings](https://gitbook.com/docs/create-content/blocks/heading)). The page title is already the page's `<h1>`, so **each editor heading is published one HTML level lower than its name**:

| What you pick in GitBook | Git Sync Markdown | Published HTML | In page outline? |
|---|---|---|---|
| Page title | `# Page title` | `<h1>` | – |
| Heading 1 | `## Heading 1` | `<h2>` | Yes |
| Heading 2 | `### Heading 2` | `<h3>` | Yes |
| Heading 3 | `#### Heading 3` | `<h4>` | No |

GitBook documents the Markdown column. The HTML column was checked against GitBook's own published heading page.

Rules that follow from this:

- **Never type the page title again as a heading.** Doing so puts a second `<h1>` on the page, which hurts SEO.
- **Use Heading 1 for main sections and Heading 2 for subsections.** Only those two levels show up in the page outline, the "On this page" list ([GitBook](https://gitbook.com/docs/create-content/blocks/heading)).
- **Don't skip a level.** Heading 3 goes directly under a Heading 2, never directly under a Heading 1.
- **Give headings you link to a custom anchor.** Use the heading's **Options** menu, then **Edit anchor**. Without a custom anchor, the link breaks when someone rewrites the heading ([GitBook](https://gitbook.com/docs/create-content/blocks/heading)).
- **Fill in the page description.** GitBook uses it for the search-engine and social-media description ([GitBook: SEO](https://gitbook.com/docs/publish/seo)). In Git Sync, it goes in the frontmatter. Quote it if it has a `:` or `#` in it:


## 6. Procedures and UI text

### Steps

Source: [MS: Writing step-by-step instructions](https://learn.microsoft.com/en-us/style-guide/procedures-instructions/writing-step-by-step-instructions).

- **Use a numbered list, with one action per step.** A procedure with only one step is a bullet, not a number.
- **Write each step as a full sentence starting with a verb.** End it with a period.
- **Say where before what.** For example, *On the **Updates** tab, select **Chrome**.*
- **Use `>` for short menu paths.** Don't bold the `>`. For example, **Settings** > **Advanced**.

| Do | Don't |
|---|---|
| 1. In the Publisher, go to the **Updates** tab.<br>2. Select **Google Chrome**.<br>3. Select **OK**. | 1. Click on the Updates tab and then find Chrome and tick the box and click OK |

For long procedures, GitBook's **stepper** block can work better than a numbered list (see [Stepper](#stepper)).

### UI elements

Source: [MS: Formatting text in instructions](https://learn.microsoft.com/en-us/style-guide/procedures-instructions/formatting-text-in-instructions).

| Element | Format | Example |
|---|---|---|
| Buttons, tabs, fields, menus | **Bold**, capitalized exactly as on screen. Leave out trailing `:` or `…`. | Select **Save as**. |
| Text the reader types | **Bold** | Enter **Contoso-Pilot**. |
| Placeholders | *Italic* | Enter *your tenant name*. |
| Keys | **Bold**, with no spaces around `+` | **Ctrl+C** |
| Error messages | In quotation marks | You see "Access denied." |
| Commands, paths, registry keys, parameters | `Code` | Run `Get-Service`. |

- **Write UI names exactly as they appear on screen. (Changed)** Version 1 said multi-word field names should only capitalize the first word. That's right when you're *designing* a label, and Microsoft agrees: new UI labels use sentence case. But when you're *referring to* UI that already exists, copy it exactly. If our product shows **Date Modified**, write **Date Modified**, and log a UI bug.
- **Say what the reader does, not how.** Use *select*, *open*, *go to*, *enter*, *clear* and *turn on* or *turn off*. Use *click* only when the action really has to be done with a mouse ([MS](https://learn.microsoft.com/en-us/style-guide/procedures-instructions/describing-interactions-with-ui)).

---

## 7. Links

| Rule | Do | Don't | Source |
|---|---|---|---|
| Use the page title as link text. | See [Configure the Publisher](#). | Click [here](#). / [This article](#) explains… | [MS](https://learn.microsoft.com/en-us/style-guide/urls-web-addresses) |
| Link text must make sense out of context, because screen readers list the links on a page. | Download the [Publisher MSI](#). | Download it [here](#). | [MS](https://learn.microsoft.com/en-us/style-guide/accessibility/writing-all-abilities) |
| Link between CimCity pages with relative links, so GitBook keeps them up to date when pages move. | `[Configure the Publisher](../publisher/configure.md)` | `[Configure the Publisher](https://docs.CimCity.com/…)` | [GitBook](https://gitbook.com/docs/create-content/formatting/inline) |
| Link to a section using a custom anchor (see [Heading levels in GitBook](#heading-levels-in-gitbook)). | `[Before you start](configure.md#before-you-start)` | A link to the page with "scroll down to…" | [GitBook](https://gitbook.com/docs/create-content/blocks/heading) |
| Use a page link block for "next step" or "related" links. | See the snippet below | A bare URL on a line by itself | [GitBook](https://gitbook.com/docs/create-content/blocks/page-link) |

```markdown
{% content-ref url="../publisher/configure.md" %}
[configure.md](../publisher/configure.md)
{% endcontent-ref %}
```

> **Changed: new-tab rule removed for GitBook.** Version 1 said external links should open in a new tab. GitBook can't do that. External links always open in the same tab, and there's no setting to change it. GitBook says this follows accessibility guidance (WCAG G200), see [GitBook: Inline content](https://gitbook.com/docs/create-content/formatting/inline). Microsoft's style guide doesn't cover new tabs at all. Outside GitBook, the CimCity rule still applies: external links open in a new tab, and CimCity links open in the same tab.

---

## 8. Images

### Rules

| Rule | Source |
|---|---|
| **Every screenshot and diagram has alt text.** Purely decorative images get empty alt text (`alt=""`). | [MS](https://learn.microsoft.com/en-us/style-guide/accessibility/alternative-text) |
| **Alt text says what the image shows and why it's there.** Write a full sentence that starts with a capital letter, ends with a period, and is 150 characters or fewer. Don't start with "Image of", and never use the file name. | [MS](https://learn.microsoft.com/en-us/style-guide/accessibility/alternative-text) |
| **No captions.** The text around the image should explain it. | **CimCity** |
| **Set the size to Large.** That's 75% of the content width. Use **Fit** (full width, up to 735px) only for wide diagrams that can't be read at Large. | **CimCity**, with sizes from [GitBook](https://gitbook.com/docs/create-content/blocks/insert-images) |
| **Add a dark-mode version for diagrams with transparent backgrounds.** Screenshots don't need one. | [GitBook](https://gitbook.com/docs/create-content/blocks/insert-images) |

| Do | Don't |
|---|---|
| `Publisher Updates tab with Google Chrome selected.` | `Image of screenshot` |
| `Flow from vendor download to Intune deployment, in four steps.` | `diagram_v3_final.png` |

### Markup

> **Git Sync gotcha:** In GitBook, the text in `![text](image.png)` becomes the **caption**, not the alt text. This breaks both the alt-text rule and the no-caption rule. Use the `<figure>` form instead.

From [GitBook: Images](https://gitbook.com/docs/create-content/blocks/insert-images):

```html
<!-- Do: alt text, no caption, Large (75%) -->
<figure><img src=".gitbook/assets/publisher-updates-tab.png" alt="Publisher Updates tab with Google Chrome selected." width="75%"></figure>

<!-- Do: light and dark versions of a diagram -->
<figure>
  <picture>
    <source srcset=".gitbook/assets/flow-dark.png" media="(prefers-color-scheme: dark)">
    <img src=".gitbook/assets/flow-light.png" alt="Flow from vendor download to Intune deployment, in four steps.">
  </picture>
</figure>

<!-- Don't: in GitBook this makes a caption and leaves no alt text -->
![Publisher Updates tab](.gitbook/assets/publisher-updates-tab.png)
```

In the editor, set alt text and size from the image's **Edit** menu, and set alignment from **Options**.

---

## 9. GitBook blocks

Use a block only when it makes the page easier to scan. All the snippets below are in GitBook's Git Sync Markdown format, as shown in GitBook's documentation.

### Hints

Hints are GitBook's callouts. There are four styles ([GitBook: Hint](https://gitbook.com/docs/create-content/blocks/hint)), and each has a set job:

| Style | Use for | Example |
|---|---|---|
| `info` | A tip or useful background | Pilot updates on a test group first. |
| `success` | Confirming the reader got something right | The Publisher is now connected to Intune. |
| `warning` | Something that will cause problems if the reader ignores it | Updates won't deploy until you sync. |
| `danger` | Something destructive or that can't be undone | Deleting the app removes it from every device. |

```markdown
{% hint style="warning" %}
Updates won't deploy until you sync the Publisher with Intune.
{% endhint %}
```

- **Use at most two hints per screen.** When everything is highlighted, nothing stands out.
- **A hint is one or two sentences.** If it's longer, it belongs in the body text.
- **Use `danger` only for actions that are destructive or can't be undone.** Use `warning` for everything else that's risky.

### Code blocks

Use a code block for anything the reader copies: commands, scripts, registry paths and JSON. Give it a title, and turn on line numbers when the text refers to specific lines ([GitBook: Code block](https://gitbook.com/docs/create-content/blocks/code-block)).

````markdown
{% code title="Check-PublisherService.ps1" lineNumbers="true" %}
```powershell
Get-Service -Name "CimCityService"
```
{% endcode %}
````

- **Always set the language.** For example, `powershell`, `json` or `xml`, so the code is highlighted correctly.
- **Use inline `code` for short values in a sentence.** That covers parameters, file names and registry values.

### Tabs

Use tabs when readers need **one** of several versions of the same content, such as Intune vs. Configuration Manager. Don't use them to hide content that every reader needs ([GitBook: Tabs](https://gitbook.com/docs/create-content/blocks/tabs)).

```markdown
{% tabs %}
{% tab title="Intune" %}
Select **Publish to Intune**.
{% endtab %}

{% tab title="ConfigMgr" %}
Select **Publish to WSUS**.
{% endtab %}
{% endtabs %}
```

### Stepper

Use a stepper for long procedures where each step has its own screenshot or sub-steps. Each step starts with a heading. You can't put an expandable block or another stepper inside a stepper ([GitBook: Stepper](https://gitbook.com/docs/create-content/blocks/stepper)).

```markdown
{% stepper %}
{% step %}
### Install the Publisher
Run the MSI and accept the defaults.
{% endstep %}

{% step %}
### Connect to Intune
On the **Intune Options** tab, select **Authenticate**.
{% endstep %}
{% endstepper %}
```

### Expandable

Use expandable blocks for optional detail, such as long logs, edge cases and FAQs. Never put a step the reader has to do in one, because readers skip collapsed content. An expandable block can only contain paragraphs, headings, lists and inline images ([GitBook: Expandable](https://gitbook.com/docs/create-content/blocks/expandable)).

```markdown
<details>

<summary>Example log output</summary>

The log shows each update the Publisher downloaded and published.

</details>
```

### Reusable content

Write text that appears on several pages once, as reusable content, so it's updated everywhere at once. Examples are prerequisites and support boilerplate ([GitBook: Reusable content](https://gitbook.com/docs/create-content/reusable-content)).

```markdown
{% include "../../.gitbook/includes/publisher-prerequisites.md" %}
```

---

## 10. Numbers and punctuation

| Rule | Do | Don't | Source |
|---|---|---|---|
| Use the Oxford comma. | Intune, Configuration Manager, and WSUS | Intune, Configuration Manager and WSUS | [MS](https://learn.microsoft.com/en-us/style-guide/punctuation/commas) |
| Put one space after a period. Don't put spaces around an em dash. | updates—and | updates — and | [MS](https://learn.microsoft.com/en-us/style-guide/top-10-tips-style-voice) |
| Spell out zero through nine. Use numerals from 10 up, and always for steps, measurements and percentages. | three apps, 12 apps, 5 GB | 3 apps, twelve apps | [MS](https://learn.microsoft.com/en-us/style-guide/numbers) |
| Don't start a sentence with a numeral. | Twelve apps failed. | 12 apps failed. | [MS](https://learn.microsoft.com/en-us/style-guide/numbers) |
| Put commas in numbers with four or more digits, except years, pixels, page numbers, and addresses. | 1,500 apps, in 2026 | 1500 apps, in 2,026 | [MS](https://learn.microsoft.com/en-us/style-guide/numbers) |
| Write *percent* in body text. *%* is fine in tables. | 40 percent of devices | 40% of devices | [MS](https://learn.microsoft.com/en-us/style-guide/numbers) |
| Write dates as *Month D, YYYY*, with the month spelled out. | October 1, 2026 | 01/10/2026, 1st October | [MS](https://learn.microsoft.com/en-us/style-guide/a-z-word-list-term-collections/term-collections/date-time-terms) |
| Write times as *AM*/*PM* with a space before. Give time zones as UTC. | 9:00 AM UTC | 9am GMT | [MS](https://learn.microsoft.com/en-us/style-guide/a-z-word-list-term-collections/term-collections/date-time-terms) |
| Put a space between a number and its unit. | 500 MB | 500MB | [MS](https://learn.microsoft.com/en-us/style-guide/a-z-word-list-term-collections/term-collections/units-of-measure-terms) |
| Don't put a period at the end of a heading or of list items that are fragments. Do end full sentences with one. | – | – | [MS](https://learn.microsoft.com/en-us/style-guide/top-10-tips-style-voice) |

---
