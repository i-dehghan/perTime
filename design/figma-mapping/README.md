# Figma inventory

[PerTime UI canvas](https://www.figma.com/design/oYDdfZHeS3luJcBxJozQbI/Pertime--Copy-?node-id=1-8)

The UI canvas contains 63 full-height frames across Provider and end user, including state variants. Shorter overlays and annotation frames are excluded from this count. The linked canvas `1:11` is empty. The admin design is not identified in the inspected UI canvas.

## Current product visual reference

The owner added `Provider.pdf` and `end user.pdf` in commit `c9a612e`.
See [Stage 48L PDF alignment](STEP-48L-PDF-ACCEPTANCE.md) for the actual
connected screens and explicit differences. The following preview inventory
is historical; it does not describe the current four-digit OTP, connected
backend, approved Vazirmatn or direct product routes.

## Angular preview routes

| Flow | Figma node | Preview |
| --- | --- | --- |
| Customer splash | `2076:10087` | `/#/customer` |
| Customer sign-in | `2076:10100` | `/#/customer/login` |
| Customer verification | `2076:10114` | `/#/customer/code` |
| Provider splash | `2033:6993` | `/#/provider` |
| Provider sign-in | `119:3476` | `/#/provider/login` |
| Provider verification | `2024:6772` | `/#/provider/code` |

Both verification screens match Figma's four slots. The phone and code inputs only drive local preview state. On loopback, the verification preview generates and fills a four-digit demo code in the browser. Dana is specified by Figma and its font files are pending. Browser and OS status bars are provided by the device.

## Provider full-height frames

| Figma node | Dimensions | Status |
| --- | --- | --- |
| `119:3469` | 400 × 874 | Pending |
| `2033:6993` | 400 × 874 | Angular preview |
| `2171:4685` | 400 × 874 | Pending |
| `2171:4711` | 400 × 874 | Pending |
| `2171:4737` | 400 × 874 | Pending |
| `2005:6385` | 400 × 874 | Pending |
| `119:3476` | 400 × 874 | Angular preview |
| `2033:7024` | 400 × 874 | Pending |
| `2024:6772` | 400 × 874 | Angular preview |
| `2024:6886` | 400 × 874 | Pending |
| `2024:6426` | 400 × 874 | Pending |
| `2024:6640` | 400 × 874 | Pending |
| `2149:4360` | 400 × 874 | Pending |
| `2040:7518` | 400 × 955 | Pending |
| `119:3587` | 400 × 874 | Pending |
| `2116:2767` | 400 × 874 | Pending |
| `119:3665` | 400 × 874 | Pending |
| `2047:8078` | 400 × 874 | Pending |
| `2065:6421` | 400 × 1263 | Pending |
| `2070:8419` | 400 × 874 | Pending |
| `2074:6829` | 400 × 874 | Pending |
| `2079:2977` | 400 × 874 | Pending |
| `2074:8394` | 400 × 1043 | Pending |
| `2075:6920` | 400 × 874 | Pending |
| `2076:7896` | 400 × 874 | Pending |
| `2129:3581` | 400 × 874 | Pending |
| `2075:7025` | 400 × 874 | Pending |
| `2155:4539` | 400 × 874 | Pending |
| `2129:5098` | 400 × 895 | Pending |
| `2129:6286` | 400 × 919 | Pending |
| `2129:5753` | 400 × 895 | Pending |
| `2129:6129` | 400 × 895 | Pending |
| `2129:6032` | 400 × 895 | Pending |
| `2075:7159` | 400 × 874 | Pending |
| `2155:5093` | 400 × 874 | Pending |
| `2075:7244` | 400 × 874 | Pending |
| `2075:7318` | 400 × 874 | Pending |
| `2129:3895` | 400 × 874ادامه بده | Pending |
| `2129:6576` | 400 × 874 | Pending |

## Customer full-height frames

| Figma node | Dimensions | Status |
| --- | --- | --- |
| `2076:10087` | 400 × 874 | Angular preview |
| `2076:10100` | 400 × 874 | Angular preview |
| `2076:10114` | 400 × 874 | Angular preview |
| `2076:10141` | 400 × 874 | Pending |
| `2076:10170` | 400 × 874 | Pending |
| `2076:10184` | 400 × 874 | Pending |
| `2149:4838` | 400 × 1162 | Pending |
| `2155:6115` | 400 × 1037 | Pending |
| `2155:5965` | 400 × 1043 | Pending |
| `2171:4763` | 400 × 874 | Pending |
| `2177:5069` | 400 × 1037 | Pending |
| `2174:4904` | 400 × 874 | Pending |
| `2177:5441` | 400 × 1043 | Pending |
| `2177:5871` | 400 × 874 | Pending |
| `2177:6018` | 400 × 874 | Pending |
| `2177:6078` | 400 × 874 | Pending |
| `2177:6163` | 400 × 874 | Pending |
| `2177:6237` | 400 × 874 | Pending |
| `2177:7246` | 400 × 874 | Pending |
| `2177:7303` | 400 × 895 | Pending |
| `2178:8534` | 400 × 895 | Pending |
| `2178:9282` | 400 × 938 | Pending |
| `2177:7576` | 400 × 874 | Pending |
| `2177:7580` | 400 × 874 | Pending |
