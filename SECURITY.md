
# Security Policy

<div align="center">

# Freefall Security Policy

**Securing Freefall. Protecting Users.**

[![Security](https://img.shields.io/badge/Security-Policy-green.svg)](https://github.com/mohammad-sheikh-shahinur-rahman/Freefall/security)
[![Responsible Disclosure](https://img.shields.io/badge/Responsible-Disclosure-blue.svg)](https://github.com/mohammad-sheikh-shahinur-rahman/Freefall)
[![Private Reporting](https://img.shields.io/badge/Private-Vulnerability%20Reporting-success.svg)](https://github.com/mohammad-sheikh-shahinur-rahman/Freefall/security/advisories/new)

</div>

## 1. Overview

The security, integrity, and privacy of Freefall and its users are important priorities.

We are committed to maintaining a responsible security process and appreciate the contributions of independent security researchers, developers, and the wider security community.

This policy explains how to report security vulnerabilities, how reports are handled, and the expectations for responsible security research.

**Project:** Freefall  
**Repository:** [mohammad-sheikh-shahinur-rahman/Freefall](https://github.com/mohammad-sheikh-shahinur-rahman/Freefall)  
**Maintainer:** Md Shahinur Rahman  
**Reporting Channel:** GitHub Private Vulnerability Reporting

---

## 2. Supported Versions

Security updates are prioritized for the latest stable version of Freefall.

| Version | Security Support |
|---|---|
| Latest Stable Release | Supported |
| Previous Releases | Best Effort |
| Development Builds | Not Guaranteed |
| Unsupported Versions | Not Supported |

Users are strongly encouraged to use the latest stable release.

---

## 3. Reporting a Vulnerability

If you discover a potential security vulnerability in Freefall, please report it privately and responsibly.

### Preferred Reporting Method

Use GitHub Private Vulnerability Reporting.

1. Visit the Freefall repository.
2. Open the **Security** tab.
3. Select **Report a vulnerability**.
4. Provide the relevant technical details.
5. Submit the report privately.

**Direct Reporting Link:**

https://github.com/mohammad-sheikh-shahinur-rahman/Freefall/security/advisories/new

### Important

Please do not publicly disclose unresolved vulnerabilities through:

- GitHub Issues
- GitHub Discussions
- Public Pull Requests
- Social Media
- Public Forums
- Other public communication channels

If private vulnerability reporting is unavailable, contact the repository maintainer through GitHub.

---

## 4. What to Include in a Security Report

To help us investigate and reproduce reported vulnerabilities, please include as much of the following information as possible:

- Vulnerability title and description.
- Affected component, file, or functionality.
- Affected version or commit hash.
- Technical explanation of the vulnerability.
- Steps to reproduce the issue.
- Proof of Concept (PoC), if available.
- Potential security impact.
- Attack prerequisites, if applicable.
- Suggested mitigation or remediation.
- Relevant logs or screenshots, if safe to share.

Please never include real users' passwords, private keys, access tokens, personal information, or other sensitive data in a report.

---

## 5. Responsible Disclosure Guidelines

We welcome responsible security research and request that researchers:

- Conduct research in good faith.
- Respect user privacy and data confidentiality.
- Avoid unauthorized access to information.
- Avoid modifying or deleting user data.
- Avoid destructive testing.
- Avoid disrupting services or degrading availability.
- Do not use vulnerabilities to compromise third-party systems.
- Limit testing to what is reasonably necessary to demonstrate an issue.
- Keep vulnerability details confidential until coordinated disclosure.
- Cooperate with the maintainer during investigation and remediation.

Security research must comply with applicable laws and regulations.

---

## 6. Vulnerability Severity Classification

Reported vulnerabilities may be classified according to their potential impact and exploitability.

| Severity | Description |
|---|---|
| Critical | Severe compromise of security, sensitive information, or system integrity. |
| High | Significant security vulnerability with substantial potential impact. |
| Medium | Meaningful security weakness with limited or conditional impact. |
| Low | Minor security issue with limited impact. |
| Informational | Security improvement, hardening suggestion, or best-practice recommendation. |

Severity assessments are determined by the maintainer based on the available technical evidence.

Where appropriate, CVSS scoring may be used to support severity assessment.

---

## 7. Vulnerability Response Process

Upon receiving a private vulnerability report, the maintainer will make reasonable efforts to:

1. Acknowledge receipt of the report.
2. Review the submitted technical information.
3. Validate and reproduce the reported issue.
4. Determine the affected components and versions.
5. Assess the vulnerability's severity and potential impact.
6. Coordinate with the reporting researcher.
7. Develop an appropriate security fix.
8. Test the proposed remediation.
9. Publish a security update or advisory when appropriate.
10. Credit the researcher with their permission.

Response and remediation times may vary depending on vulnerability complexity, severity, available evidence, and development requirements.

---

## 8. Response and Remediation Timeline

We aim to handle security reports promptly and responsibly.

The following are target timelines, not guaranteed service-level commitments.

| Activity | Target Timeline |
|---|---|
| Initial Acknowledgment | Within 72 hours |
| Initial Assessment | Within 7 days |
| Vulnerability Validation | As soon as reasonably possible |
| Remediation Planning | Based on severity |
| Security Fix | Based on complexity and severity |
| Public Disclosure | After coordination and remediation |

Critical vulnerabilities will receive priority attention.

If additional investigation is required, the researcher will be informed when reasonably possible.

---

## 9. Coordinated Vulnerability Disclosure

Freefall supports Coordinated Vulnerability Disclosure (CVD).

We encourage researchers and maintainers to work together to:

- Confirm reported vulnerabilities.
- Understand their potential impact.
- Develop and test security fixes.
- Coordinate public disclosure.
- Minimize risks to users.

Researchers are requested to allow a reasonable remediation period before publicly disclosing unresolved vulnerabilities.

Disclosure dates should be agreed upon between the researcher and the maintainer whenever possible.

---

## 10. Security Updates and Advisories

Security fixes and relevant announcements may be published through:

- GitHub Security Advisories.
- GitHub Releases.
- Security-related commits.
- Repository announcements.
- Updated documentation.

Users should install the latest stable release to benefit from security improvements.

Where appropriate, advisories may include:

- Vulnerability descriptions.
- Affected versions.
- Severity assessments.
- Mitigation instructions.
- Fixed versions.
- Researcher acknowledgments.

---

## 11. Security Best Practices for Users

Users are encouraged to follow these security practices:

- Always use the latest stable release.
- Download software only from trusted project sources.
- Verify release information before installation.
- Avoid running untrusted or modified builds.
- Protect credentials and sensitive information.
- Keep the operating system and dependencies updated.
- Report suspicious behavior through the official security reporting channel.

---

## 12. Researcher Recognition

We sincerely appreciate security researchers who responsibly contribute to improving Freefall.

With the researcher's permission, we may acknowledge their contributions through:

- GitHub Security Advisories.
- Security acknowledgments.
- Project documentation.
- Release notes.
- Acknowledgment sections.

Researchers may choose to remain anonymous.

Submission of a vulnerability report does not automatically guarantee financial compensation, bug bounty payments, employment, or other rewards.

---

## 13. Safe Harbor

We support good-faith security research conducted in accordance with this policy.

To the extent permitted by applicable law, the maintainer will not pursue legal action solely because of authorized, good-faith security research that follows the guidelines in this policy.

Researchers are expected to:

- Act in good faith.
- Avoid privacy violations.
- Avoid destructive activities.
- Avoid accessing or modifying unauthorized data.
- Report vulnerabilities privately.
- Follow applicable laws and regulations.

This safe harbor does not authorize unlawful access, attacks against third-party systems, destructive testing, service disruption, or activities outside the scope of this policy.

---

## 14. Out of Scope

The following activities are generally outside the scope of this security policy unless they demonstrate a concrete security vulnerability:

- General feature requests.
- Cosmetic or visual issues.
- Documentation errors without security impact.
- Theoretical vulnerabilities without a reasonable demonstration.
- Social engineering attacks.
- Physical attacks against users or infrastructure.
- Denial-of-service testing without prior authorization.
- Vulnerabilities in unrelated third-party services.
- Issues requiring unrealistic user interaction or assumptions without demonstrable impact.

Reports involving third-party dependencies may be reviewed when they demonstrate a security impact on Freefall.

---

## 15. Third-Party Dependencies

Freefall may rely on third-party libraries, frameworks, tools, or other external components.

Security issues originating from third-party dependencies may be evaluated based on:

- Whether the affected dependency is used by Freefall.
- Whether the vulnerable functionality is reachable.
- Whether Freefall is affected by the vulnerability.
- Whether an upstream security fix is available.
- Whether a mitigation can be implemented.

Where appropriate, upstream maintainers may also be notified.

---

## 16. Privacy and Confidentiality

Security reports may contain sensitive technical information.

We aim to:

- Handle private reports confidentially.
- Limit disclosure to individuals who need the information for investigation and remediation.
- Avoid publishing sensitive personal information.
- Obtain permission before publicly identifying researchers.
- Avoid exposing exploit details before coordinated disclosure.

Researchers should also avoid submitting unnecessary personal or confidential information.

---

## 17. Security Policy Changes

This policy may be updated periodically to reflect:

- Changes in project architecture.
- New security requirements.
- Updated reporting procedures.
- Changes in supported versions.
- Improvements in vulnerability management.

The latest version of this document will be maintained in the root directory of the Freefall repository.

---

## 18. Contact and Official Channels

**Project:** Freefall

**Maintainer:** Md Shahinur Rahman

**GitHub Repository:**

https://github.com/mohammad-sheikh-shahinur-rahman/Freefall

**Private Vulnerability Reporting:**

https://github.com/mohammad-sheikh-shahinur-rahman/Freefall/security/advisories/new

**Preferred Communication:** GitHub Private Vulnerability Reporting.

Please use the official reporting channel for all security-related matters.

---

## 19. Acknowledgment

We thank all responsible security researchers, developers, and community contributors who help identify, report, and resolve security vulnerabilities.

Your responsible contributions help make Freefall safer, more reliable, and more trustworthy.

---

<div align="center">

**Freefall Security Policy**

**Maintained by Md Shahinur Rahman**

*Building responsibly. Securing continuously.*

© Freefall Project. All rights reserved.

</div>
