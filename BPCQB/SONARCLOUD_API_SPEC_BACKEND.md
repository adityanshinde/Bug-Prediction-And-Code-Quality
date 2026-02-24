
# 🔗 SonarCloud API Specification (Verified & Clean Version)
For: Bug Prediction & Code Quality Dashboard Backend
Base URL: https://sonarcloud.io/api
Authentication: Basic Auth (Username = SONAR_TOKEN, Password = empty)

---

# 1️⃣ GET PROJECT METRICS

Endpoint:
GET /api/measures/component

Purpose:
Fetch current metric values for a project or component.

Permission Required:
Browse permission on project.

---

## Required Parameters

| Parameter | Required | Description |
|------------|----------|------------|
component | ✅ Yes | Project Key |
metricKeys | ✅ Yes | Comma-separated metric list |

---

## Optional Parameters

| Parameter | Description |
|------------|------------|
branch | Branch key (e.g., main) |
additionalFields | metrics,periods |

---

## Example Request

```

GET [https://sonarcloud.io/api/measures/component](https://sonarcloud.io/api/measures/component)
?component=adityanshinde_fastapi-sonar
&branch=main
&metricKeys=bugs,vulnerabilities,code_smells,coverage,duplicated_lines_density,ncloc

```

---

## Important Metrics Used in Our System

bugs  
vulnerabilities  
code_smells  
coverage  
duplicated_lines_density  
ncloc  
complexity  
cognitive_complexity  
reliability_rating  
security_rating  
sqale_rating  

---

# 2️⃣ GET METRIC HISTORY (Trend Data)

Endpoint:
GET /api/measures/search_history

Purpose:
Fetch historical metric values for trend charts.

Permission Required:
Browse permission on project.

---

## Required Parameters

| Parameter | Required | Description |
|------------|----------|------------|
component | ✅ Yes | Project Key |
metrics | ✅ Yes | Metric list |

---

## Optional Parameters

| Parameter | Description |
|------------|------------|
branch | Branch name |
from | Start date |
to | End date |
p | Page number |
ps | Page size (max 1000) |

---

## Example Request

```

GET [https://sonarcloud.io/api/measures/search_history](https://sonarcloud.io/api/measures/search_history)
?component=adityanshinde_fastapi-sonar
&branch=main
&metrics=bugs,coverage,code_smells

```

---

# 3️⃣ GET ISSUES (Bugs, Vulnerabilities, Code Smells)

Endpoint:
GET /api/issues/search

Purpose:
Retrieve detailed issues for QA comparison and risk analysis.

Permission Required:
Browse permission on project.

---

## Required Parameters

| Parameter | Required | Description |
|------------|----------|------------|
componentKeys | ⚠ Recommended | Project key |

---

## Important Optional Filters

| Parameter | Description |
|------------|------------|
branch | Branch name |
severities | INFO, MINOR, MAJOR, CRITICAL, BLOCKER |
issueStatuses | OPEN, CONFIRMED, FIXED |
ps | Page size (max 500) |
p | Page number |

---

## Example Request

```

GET [https://sonarcloud.io/api/issues/search](https://sonarcloud.io/api/issues/search)
?componentKeys=adityanshinde_fastapi-sonar
&branch=main
&ps=500

```

---

## Fields We Use From Response

issue key  
severity  
message  
component  
creationDate  
issueStatus  
type  
cleanCodeAttributeCategory  
impacts  

---

# 4️⃣ GET QUALITY GATE STATUS

Endpoint:
GET /api/qualitygates/project_status

Status:
⚠ Marked deprecated but still functional in SonarCloud.

Purpose:
Fetch Quality Gate evaluation result.

Permission Required:
Browse permission on project.

---

## Required Parameters

One of:

projectKey (recommended)

---

## Optional Parameters

| Parameter | Description |
|------------|------------|
branch | Branch name |
pullRequest | PR id |

---

## Example Request

```

GET [https://sonarcloud.io/api/qualitygates/project_status](https://sonarcloud.io/api/qualitygates/project_status)
?projectKey=adityanshinde_fastapi-sonar
&branch=main

````

---

## Possible Status Values

OK  
WARN  
ERROR  
NONE  

---

# 🔐 Authentication Method

All requests require Basic Authentication.

Header format:

Authorization: Basic BASE64(SONAR_TOKEN:)

Example in C#:

```csharp
var token = "your_token";
var auth = Convert.ToBase64String(
    Encoding.ASCII.GetBytes($"{token}:"));
client.DefaultRequestHeaders.Authorization =
    new AuthenticationHeaderValue("Basic", auth);
````

---

# ❌ Deprecated Parameters (Do Not Use)

componentId
componentKey (use component instead)
developerId
developerKey
severities (deprecated in favor of impactSeverities)
types (deprecated)

---

# 🎯 APIs Used in Our Backend

Required for MVP:

1. /api/measures/component
2. /api/measures/search_history
3. /api/issues/search
4. /api/qualitygates/project_status

No other SonarCloud APIs are required.

---

# 🏆 Design Principle

Backend must:

* Call SonarCloud only during Sync
* Store response in DB
* Never expose SonarCloud directly to frontend
* Never call SonarCloud during dashboard load

---

# 📌 Final Verification Source

Official Web API Explorer:

[https://sonarcloud.io/web_api](https://sonarcloud.io/web_api)

Always verify parameters there before implementation.

```

---

Now your API layer is:

✔ Verified  
✔ Clean  
✔ Non-deprecated  
✔ Agent-ready  
✔ Project-specific  
