// Copyright 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
// http://www.apache.org/licenses/LICENSE-2.0
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// Modified to label the regenerated personal route contracts (2026-12-31).
// Modified to keep the generated contract notice current across API revisions (2026-12-31).

import { readFile, writeFile } from 'node:fs/promises'
import { URL } from 'node:url'

const path = new URL('../src/shared/api-schema.ts', import.meta.url)
const banner = `/* Copyright 2026 Anex contributors\n * Licensed under the Apache License, Version 2.0 (the "License");\n * you may not use this file except in compliance with the License.\n * You may obtain a copy of the License at\n * http://www.apache.org/licenses/LICENSE-2.0\n * Unless required by applicable law or agreed to in writing, software\n * distributed under the License is distributed on an "AS IS" BASIS,\n * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.\n * See the License for the specific language governing permissions and\n * limitations under the License.\n * Modified to include the current Gateway contract (2026-12-31).\n */\n\n`
const current = await readFile(path, 'utf8')
if (!current.includes('Copyright 2026 Anex contributors')) await writeFile(path, banner + current)
