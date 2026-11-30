// Shared form rules and messages (FR-140). Every form uses these so the same problem is always
// described the same way. They mirror the API's rules for instant feedback; the server still checks
// everything (constitution Principle I).
//
// Each *Rules object plugs straight into react-hook-form: register('email', emailRules).

const trimmedLength = (value) => (value ?? '').trim().length

export const nameRules = {
  validate: (value) => trimmedLength(value) > 0 || 'Name is required.',
  maxLength: { value: 100, message: 'Name can be up to 100 characters.' },
}

export const emailRules = {
  required: 'Email is required.',
  pattern: {
    value: /^[^\s@]+@[^\s@]+\.[^\s@]+$/,
    message: 'Enter a valid email address, like name@example.com.',
  },
}

const PASSWORD_MESSAGE = 'Password must be at least 8 characters and include a letter and a number.'

export const passwordRules = {
  required: 'Password is required.',
  minLength: { value: 8, message: PASSWORD_MESSAGE },
  pattern: { value: /^(?=.*[A-Za-z])(?=.*\d).+$/, message: PASSWORD_MESSAGE },
}

// getValues comes from useForm(); the confirm field compares against the current password.
export const confirmPasswordRules = (getValues, passwordField = 'password') => ({
  required: 'Type your password again to confirm it.',
  validate: (value) => value === getValues(passwordField) || 'Passwords do not match. Type the same password again.',
})

export const titleRules = {
  validate: (value) => trimmedLength(value) > 0 || 'Title is required (up to 150 characters).',
  maxLength: { value: 150, message: 'Title is required (up to 150 characters).' },
}

export const descriptionRules = {
  validate: (value) => trimmedLength(value) > 0 || 'Description is required (up to 5,000 characters).',
  maxLength: { value: 5000, message: 'Description is required (up to 5,000 characters).' },
}

export const categoryRules = {
  required: 'Choose the category that best matches your problem.',
}

// A comment needs text unless at least one image is attached (FR-115).
export const commentRules = (hasImages = false) => ({
  validate: (value) => hasImages || trimmedLength(value) > 0 || 'Write a message or attach an image.',
  maxLength: { value: 5000, message: 'Messages can be up to 5,000 characters.' },
})

export const reopenReasonRules = {
  validate: (value) => {
    const length = trimmedLength(value)
    if (length < 10) return 'Tell us why you are re-opening the ticket (at least 10 characters).'
    if (length > 2000) return 'The reason can be up to 2,000 characters.'
    return true
  },
}

// 60, the same limit as the API's CategoryRequest (data-model: name 1–60 chars).
export const categoryNameRules = {
  validate: (value) => trimmedLength(value) > 0 || 'Category name is required (up to 60 characters).',
  maxLength: { value: 60, message: 'Category name is required (up to 60 characters).' },
}

// Same limits as the API (FR-111, FR-112). The server checks the file's real content; the browser
// can only check the reported type and the extension.
export const IMAGE_RULES = {
  maxFiles: 5,
  maxBytes: 5 * 1024 * 1024,
  types: ['image/jpeg', 'image/png'],
  extensions: ['.jpg', '.jpeg', '.png'],
}

// Checks newly chosen files. Returns { accepted, errors }: the files that pass, and one message per
// problem, naming the file. alreadyChosen = how many images are already attached to this post.
export function validateImages(files, alreadyChosen = 0) {
  const accepted = []
  const errors = []

  for (const file of Array.from(files)) {
    const name = file.name
    const extension = name.slice(name.lastIndexOf('.')).toLowerCase()

    if (!IMAGE_RULES.types.includes(file.type) || !IMAGE_RULES.extensions.includes(extension)) {
      errors.push(`${name} is not allowed. Only JPG and PNG images can be attached.`)
    } else if (file.size === 0) {
      errors.push(`${name} is empty.`)
    } else if (file.size > IMAGE_RULES.maxBytes) {
      errors.push(`${name} is larger than 5 MB.`)
    } else if (alreadyChosen + accepted.length >= IMAGE_RULES.maxFiles) {
      errors.push('You can attach up to 5 images.')
      break
    } else {
      accepted.push(file)
    }
  }

  return { accepted, errors }
}

// Puts the API's field errors ({ errors: { title: ['...'] } }) next to the matching form fields.
// Returns the messages that matched no field, for a summary at the top of the form (FR-141).
// The API sends camelCase field names, which match our form field names.
export function applyServerErrors(error, setError, fieldNames) {
  const leftover = []

  for (const [field, messages] of Object.entries(error?.errors ?? {})) {
    if (fieldNames.includes(field)) {
      setError(field, { type: 'server', message: messages[0] })
    } else {
      leftover.push(...messages)
    }
  }

  // No field errors at all (e.g. 403, 503 upload_failed): show the general message.
  if (leftover.length === 0 && Object.keys(error?.errors ?? {}).length === 0 && error?.message) {
    leftover.push(error.message)
  }

  return leftover
}
