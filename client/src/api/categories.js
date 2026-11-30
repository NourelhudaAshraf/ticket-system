import client from './client.js'

// Non-deleted categories sorted by name (customers get only id and name). { includeDeleted: true }
// (admins only) adds deleted ones, each with isDeleted: true — used by the admin's ticket filter.
export const listCategories = ({ includeDeleted = false } = {}) =>
  client.get('/categories', { params: includeDeleted ? { includeDeleted } : undefined }).then((r) => r.data)

// Admin only. { name, defaultAgentId } → the saved category; the default agent moves into it.
// 409 category_deleted_exists (with error.categoryId) when the name belongs to a deleted category.
export const createCategory = (category) => client.post('/categories', category).then((r) => r.data)

// Brings a deleted category back (same name, its old tickets) with this default agent → the category.
export const restoreCategory = (id, { defaultAgentId }) =>
  client.post(`/categories/${id}/restore`, { defaultAgentId }).then((r) => r.data)

export const updateCategory = (id, category) => client.put(`/categories/${id}`, category).then((r) => r.data)

// Soft delete: hidden everywhere, but existing tickets keep showing its name.
export const deleteCategory = (id) => client.delete(`/categories/${id}`)
